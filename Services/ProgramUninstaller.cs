using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DecyberTools.Services;

/// <summary>Programa clásico en la lista de Windows. Los de MSIX o la tienda no están aquí: los retira Windows.</summary>
public sealed record InstalledProgram(string Name, RegistryHive Hive, RegistryView View, string KeyPath, string Folder, string Command, string Icon = "")
{
    public bool IsInstalled
    {
        get
        {
            using var root = RegistryKey.OpenBaseKey(Hive, View);
            using var key = root.OpenSubKey(KeyPath);
            return key?.GetValue("DisplayName") is not null;
        }
    }
}

/// <summary>Lo que WinGet no hace cuando falla una desinstalación: ver si el programa está abierto y usar su propio desinstalador.</summary>
public static partial class ProgramUninstaller
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>Devuelve null si no está o si hay varios y no se sabe cuál es.</summary>
    public static InstalledProgram? Find(string id, string name) => Find(id, name, ReadAll().ToList());

    internal static InstalledProgram? Find(string id, string name, IReadOnlyList<InstalledProgram> all)
    {
        if (id.StartsWith(@"ARP\", StringComparison.OrdinalIgnoreCase))
        {
            var parts = id.Split('\\', 4);
            if (parts.Length < 4) return null;
            var hive = parts[1].Equals("User", StringComparison.OrdinalIgnoreCase) ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
            return Single(all.Where(p => p.Hive == hive && p.KeyPath.EndsWith('\\' + parts[3], StringComparison.OrdinalIgnoreCase)));
        }
        var wanted = Simplify(name.TrimEnd('…'));
        if (wanted.Length < 3) return null;
        return name.EndsWith('…')
            ? Single(all.Where(p => Simplify(p.Name).StartsWith(wanted, StringComparison.Ordinal)))
            : Single(all.Where(p => Simplify(p.Name) == wanted));
    }

    private static InstalledProgram? Single(IEnumerable<InstalledProgram> found) => found.Take(2).ToList() is [var only] ? only : null;
    internal static string Simplify(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    internal static IEnumerable<InstalledProgram> ReadAll()
    {
        foreach (var (hive, view) in new[] { (RegistryHive.CurrentUser, RegistryView.Default), (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32) })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var list = root.OpenSubKey(UninstallPath);
            foreach (var id in list?.GetSubKeyNames() ?? [])
            {
                using var key = list!.OpenSubKey(id);
                if (key?.GetValue("DisplayName") is not string name || key.GetValue("SystemComponent") is 1) continue;
                var command = key.GetValue("UninstallString") as string ?? "";
                var folder = (key.GetValue("InstallLocation") as string ?? "").Trim('"', ' ');
                if (folder.Length == 0 && Split(command) is { } parts && Path.IsPathFullyQualified(parts.File)) folder = Path.GetDirectoryName(parts.File) ?? "";
                yield return new(name, hive, view, $@"{UninstallPath}\{id}", IsOwnFolder(folder) ? Path.GetFullPath(folder) : "", command, key.GetValue("DisplayIcon") as string ?? "");
            }
        }
    }

    /// <summary>Descarta carpetas compartidas: cerrar todo lo que hay en ellas afectaría a otros programas.</summary>
    internal static bool IsOwnFolder(string folder)
    {
        if (folder.Length == 0 || !Path.IsPathFullyQualified(folder)) return false;
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string Known(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var local = Known(Environment.SpecialFolder.LocalApplicationData);
        string[] shared = [Path.GetPathRoot(full)!, Known(Environment.SpecialFolder.ProgramFiles), Known(Environment.SpecialFolder.ProgramFilesX86), Known(Environment.SpecialFolder.CommonProgramFiles),
            Known(Environment.SpecialFolder.CommonApplicationData), Known(Environment.SpecialFolder.UserProfile), Known(Environment.SpecialFolder.ApplicationData), local, Path.Combine(local, "Programs"), Path.GetTempPath()];
        return !shared.Any(s => Path.TrimEndingDirectorySeparator(s).Equals(full, StringComparison.OrdinalIgnoreCase))
            && !IsInside(full, Known(Environment.SpecialFolder.Windows)) && !full.Contains(@"\Package Cache\", StringComparison.OrdinalIgnoreCase)
            && !IsInside(AppContext.BaseDirectory, full);
    }

    private static bool IsInside(string path, string folder) =>
        (Path.TrimEndingDirectorySeparator(path) + '\\').StartsWith(Path.TrimEndingDirectorySeparator(folder) + '\\', StringComparison.OrdinalIgnoreCase);

    /// <summary>Procesos abiertos desde la carpeta del programa. Quien llama los libera.</summary>
    public static List<Process> GetRunning(InstalledProgram program)
    {
        var found = new List<Process>();
        if (program.Folder.Length == 0) return found;
        foreach (var process in Process.GetProcesses())
        {
            try { if (process.MainModule?.FileName is { } file && IsInside(file, program.Folder)) { found.Add(process); continue; } }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException) { }
            process.Dispose();
        }
        return found;
    }

    public static async Task CloseAsync(IReadOnlyList<Process> processes)
    {
        foreach (var p in processes) try { p.CloseMainWindow(); } catch (InvalidOperationException) { }
        foreach (var p in processes)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            try { await p.WaitForExitAsync(limit.Token); }
            // Muchos se quedan junto al reloj al cerrar la ventana.
            catch (OperationCanceledException) { try { p.Kill(); await p.WaitForExitAsync(); } catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { } }
            catch (InvalidOperationException) { }
            p.Dispose();
        }
    }

    /// <summary>Abre el desinstalador del propio programa, con sus ventanas, y espera a que se cierre.</summary>
    public static async Task RunOwnAsync(InstalledProgram program)
    {
        if (Split(program.Command) is not { } parts) throw new FileNotFoundException("El programa no tiene desinstalador.");
        if (Path.IsPathFullyQualified(parts.File) && !File.Exists(parts.File)) throw new FileNotFoundException("El desinstalador del programa ya no existe.");
        using var process = Process.Start(new ProcessStartInfo(parts.File, parts.Arguments) { UseShellExecute = true });
        if (process is not null) await process.WaitForExitAsync();
    }

    /// <summary>Muchos desinstaladores terminan el trabajo en segundo plano, un poco después de cerrarse.</summary>
    public static async Task<bool> WaitUntilGoneAsync(InstalledProgram program, int seconds)
    {
        for (var i = 0; i < seconds * 2 && program.IsInstalled; i++) await Task.Delay(500);
        return !program.IsInstalled;
    }

    internal static (string File, string Arguments)? Split(string command)
    {
        command = Environment.ExpandEnvironmentVariables(command.Trim());
        var match = CommandLine().Match(command);
        if (!match.Success) return null;
        var (file, arguments) = (match.Groups["q"].Success ? match.Groups["q"].Value : match.Groups["p"].Value, match.Groups["a"].Value.Trim());
        // Muchos MSI registran /I, que abre «modificar» en vez de desinstalar.
        if (Path.GetFileNameWithoutExtension(file).Equals("msiexec", StringComparison.OrdinalIgnoreCase)) arguments = MsiInstall().Replace(arguments, "/X{");
        return (file, arguments);
    }

    [GeneratedRegex("""^(?:"(?<q>[^"]+)"|(?<p>.+?\.exe)(?=\s|$))(?<a>.*)$""", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex CommandLine();
    [GeneratedRegex(@"/I\s*\{", RegexOptions.IgnoreCase)] private static partial Regex MsiInstall();
}
