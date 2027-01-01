using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.IO;
using DecyberTools.Models;

namespace DecyberTools.Services;

public sealed class WingetService
{
    public async Task<(bool Found, string Version)> CheckWingetAsync()
    {
        var result = await RunAsync("--version");
        return (result.ExitCode == 0, result.StdOut.Trim());
    }

    public async Task<List<PackageUpdate>> GetUpdatesAsync(bool includeUnknown = true, bool includePinned = true)
    {
        var extras = (includeUnknown ? " --include-unknown" : "") + (includePinned ? " --include-pinned" : "");
        var result = await RunAsync($"upgrade{extras} --accept-source-agreements --disable-interactivity");
        if (result.ExitCode != 0 && string.IsNullOrWhiteSpace(result.StdOut))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.StdErr) ? "WinGet no pudo consultar las actualizaciones." : result.StdErr.Trim());
        return ParseUpgradeTable(result.StdOut);
    }

    public async Task<(bool Success, string Output)> UpgradeAsync(PackageUpdate package, bool silent, IProgress<WingetProgress>? progress = null)
    {
        var silentArg = silent ? " --silent" : "";
        var args = $"upgrade --id {Quote(package.Id)} --exact{silentArg} --accept-source-agreements --accept-package-agreements --disable-interactivity";
        var result = await RunAsync(args, progress, package.Id);
        if (result.ExitCode == 0) return (true, Combine(result));
        var output = Combine(result);
        if (output.Contains("0x80073d28", StringComparison.OrdinalIgnoreCase))
        {
            progress?.Report(new("Instalando como administrador"));
            return await RunElevatedWingetAsync(args, "Actualización");
        }
        return (false, output);
    }

    public static bool RequiresInstallerMigration(string output) =>
        output.Contains("tecnología de instalación es diferente", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("installer technology is different", StringComparison.OrdinalIgnoreCase);

    public static bool UpgradeFailedDuringUninstall(string output) =>
        output.Contains("Iniciando la desinstalación de paquete", StringComparison.OrdinalIgnoreCase) &&
        output.Contains("1603", StringComparison.OrdinalIgnoreCase);

    public static bool ProprietaryUninstallerFailed(string output) =>
        output.Contains("4294967295", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("0xFFFFFFFF", StringComparison.OrdinalIgnoreCase);

    public static bool WasUacCancelled(string output) =>
        output.Contains("Ha cancelado la instalación", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("cancelada en la solicitud UAC", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("cancelled the installation", StringComparison.OrdinalIgnoreCase);

    public async Task<(bool Success, string Output)> MigratePackageAsync(string id, bool silent, IProgress<WingetProgress>? progress = null)
    {
        progress?.Report(new(WingetProgressReader.Removing));
        var u = await UninstallAsync(id, silent);
        if (!u.Success) return (false, "No se pudo retirar la versión anterior." + Environment.NewLine + u.Output);
        var i = await InstallAsync(id, silent, progress);
        return i.Success ? (true, "Migración completada.") :
            (false, "La versión anterior se retiró, pero falló la instalación nueva." + Environment.NewLine + i.Output);
    }

    private static async Task<(bool Success, string Output)> RunElevatedWingetAsync(string arguments, string operation)
    {
        var psi = new ProcessStartInfo { FileName="winget.exe", Arguments=arguments, UseShellExecute=true, Verb="runas",
            WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.System) };
        try {
            using var p=new Process{StartInfo=psi}; p.Start(); await p.WaitForExitAsync();
            return p.ExitCode==0 ? (true,$"{operation} realizada correctamente con permisos de administrador.") :
                (false,$"{operation} elevada terminó con código {p.ExitCode} (0x{unchecked((uint)p.ExitCode):X8}).");
        }
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223)
        { return (false,$"{operation} cancelada en la solicitud UAC."); }
    }

    /// <summary>Devuelve ID → versión instalada de los paquetes pedidos.</summary>
    public async Task<Dictionary<string, string>> GetInstalledIdsAsync(IEnumerable<string> ids)
    {
        var wanted = ids.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0) return installed;

        // winget export produce JSON estructurado con PackageIdentifier y evita depender
        // del espaciado/localización de la tabla de `winget list` (casos como WinSCP).
        var temp = Path.Combine(Path.GetTempPath(), $"wgu-export-{Guid.NewGuid():N}.json");
        try
        {
            var result = await RunAsync($"export -o {Quote(temp)} --include-versions --accept-source-agreements --disable-interactivity");
            if (File.Exists(temp))
            {
                using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(temp));
                foreach (var (id, version) in EnumeratePackages(doc.RootElement))
                    if (wanted.Contains(id)) installed[id] = version;
                return installed;
            }

            // Fallback para sistemas donde `winget export` no esté disponible.
            foreach (var id in wanted)
                if (await IsInstalledAsync(id)) installed[id] = "";
            return installed;
        }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }

    public async Task<bool> IsInstalledAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        var result = await RunAsync($"list --id {Quote(id)} --exact --accept-source-agreements --disable-interactivity");
        return result.StdOut.Contains(id, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<(string Id, string Version)> EnumeratePackages(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("PackageIdentifier", out var id) && id.GetString() is { Length: > 0 } value)
                yield return (value, element.TryGetProperty("Version", out var version) ? version.GetString() ?? "" : "");
            foreach (var property in element.EnumerateObject())
                foreach (var nested in EnumeratePackages(property.Value)) yield return nested;
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                foreach (var nested in EnumeratePackages(item)) yield return nested;
    }

    public async Task<List<InstalledPackage>> GetInstalledPackagesAsync()
    {
        var result = await RunAsync("list --accept-source-agreements --disable-interactivity");
        if (result.ExitCode != 0 && string.IsNullOrWhiteSpace(result.StdOut))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.StdErr) ? "WinGet no pudo consultar las aplicaciones instaladas." : result.StdErr.Trim());
        return ParseInstalledTable(result.StdOut);
    }

    public async Task<List<SoftwareItem>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var result = await RunAsync($"search {Quote(query.Trim())} --accept-source-agreements --disable-interactivity");
        if (result.ExitCode != 0 && string.IsNullOrWhiteSpace(result.StdOut))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.StdErr) ? "WinGet no pudo realizar la búsqueda." : result.StdErr.Trim());
        return ParseSearchTable(result.StdOut);
    }

    public async Task<InstallerInfo?> GetInstallerAsync(string id)
    {
        var result = await RunAsync($"show --id {Quote(id)} --exact --accept-source-agreements --disable-interactivity");
        return result.ExitCode == 0 ? InstallerPrefetcher.Parse(id, result.StdOut) : null;
    }

    public async Task<string> ShowPackageAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "";
        var result = await RunAsync($"show --id {Quote(id)} --exact --accept-source-agreements --disable-interactivity");
        var output = Combine(result);
        return string.IsNullOrWhiteSpace(output) ? $"No se pudieron obtener detalles de {id}." : output;
    }

    public async Task<(bool Success, string Output)> InstallAsync(string id, bool silent, IProgress<WingetProgress>? progress = null)
    {
        var silentArg = silent ? " --silent" : "";
        var args = $"install --id {Quote(id)} --exact{silentArg} --accept-source-agreements --accept-package-agreements --disable-interactivity";
        var result = await RunAsync(args, progress, id);
        return (result.ExitCode == 0, Combine(result));
    }

    public static bool IsProtectedPackage(string id) => ProtectedPackageIds.Contains(id);

    private static readonly HashSet<string> ProtectedPackageIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.Edge"
    };

    public async Task<(bool Success, string Output)> UninstallAsync(string id, bool silent, string source = "winget")
    {
        if (IsProtectedPackage(id))
            return (false, "Componente protegido de Windows: esta aplicación no se desinstala desde Decyber Tools.");

        var silentArg = silent ? " --silent" : "";
        // Los programas que no vienen de un origen de WinGet (ARP/MSIX) fallan si se indica --source.
        var sourceArg = string.IsNullOrWhiteSpace(source) ? "" : $" --source {Quote(source)}";
        var args = $"uninstall --id {Quote(id)} --exact{sourceArg}{silentArg} --accept-source-agreements --disable-interactivity";

        // Primero usamos el contexto normal del usuario. WinGet bloquea operaciones
        // elevadas sobre paquetes instalados únicamente en scope usuario (0x8A15007D).
        var normal = await RunAsync(args);
        if (normal.ExitCode == 0)
            return (true, string.IsNullOrWhiteSpace(Combine(normal)) ? "Desinstalación realizada con éxito." : Combine(normal));

        if (normal.ExitCode == unchecked((int)0x8A15007D))
            return (false, ExplainUninstallExitCode(normal.ExitCode));

        var output = Combine(normal);
        var embedded1603 = output.Contains("1603", StringComparison.OrdinalIgnoreCase);
        var proprietaryFailure = ProprietaryUninstallerFailed(output);

        if (proprietaryFailure)
            return (false,
                "El desinstalador propio de la aplicación devolvió 0xFFFFFFFF. " +
                "No se fuerza una desinstalación automática porque puede requerir cerrar la aplicación, usar su desinstalador propio o retirarla desde Aplicaciones instaladas."
                + Environment.NewLine + output);

        // WinGet puede encapsular el 1603 real dentro de 0x8A150030.
        // En ese caso sí reintentamos con elevación.
        if (ShouldRetryElevated(normal.ExitCode) || embedded1603)
        {
            var elevated = await RunElevatedAsync(args);
            if (elevated.Success) return elevated;

            return (false,
                "La desinstalación falló en contexto de usuario y también al reintentar con permisos de administrador."
                + Environment.NewLine + elevated.Output);
        }

        return (false, string.IsNullOrWhiteSpace(output)
            ? ExplainUninstallExitCode(normal.ExitCode)
            : ExplainUninstallExitCode(normal.ExitCode) + Environment.NewLine + output);
    }

    private static bool ShouldRetryElevated(int code) => code is 5 or 740 or 1603;

    private static async Task<(bool Success, string Output)> RunElevatedAsync(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "winget.exe",
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System)
        };

        try
        {
            using var process = new Process { StartInfo = psi };
            process.Start();
            await process.WaitForExitAsync();

            if (process.ExitCode == 0)
                return (true, "Desinstalación realizada con éxito (ejecutada como administrador).");

            return (false, ExplainUninstallExitCode(process.ExitCode));
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "La desinstalación fue cancelada en la solicitud de permisos de administrador (UAC).");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException("No se pudo iniciar WinGet con privilegios de administrador.", ex);
        }
    }


    private static string ExplainUninstallExitCode(int code)
    {
        var hex = $"0x{unchecked((uint)code):X8}";
        return code switch
        {
            1603 => "El desinstalador devolvió 1603. Suele indicar permisos, un proceso en uso o un fallo del instalador.",
            532 => "El desinstalador devolvió 532. El paquete no permite completar esta desinstalación en las condiciones actuales.",
            unchecked((int)0x8A150030) => $"WinGet no pudo completar la desinstalación ({hex}). Se revisará también el código real devuelto por el desinstalador.",
            unchecked((int)0x8A15007D) => $"WinGet rechazó la operación ({hex}): el paquete está instalado para el usuario y no puede administrarse desde un contexto elevado.",
            5 => "Acceso denegado. La operación puede requerir permisos de administrador.",
            740 => "Windows indica que la operación requiere elevación de privilegios.",
            _ => $"La desinstalación terminó con el código {code} ({hex})."
        };
    }

    private static string Combine(ProcessResult result) => WingetProgressReader.Clean(result.StdOut + Environment.NewLine + result.StdErr).Trim();
    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static async Task<ProcessResult> RunAsync(string arguments, IProgress<WingetProgress>? progress = null, string packageId = "")
    {
        var psi = new ProcessStartInfo
        {
            FileName = "winget.exe",
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        try
        {
            using var process = new Process { StartInfo = psi };
            var started = DateTime.UtcNow;
            process.Start();
            var stderrTask = process.StandardError.ReadToEndAsync();
            if (progress is null)
            {
                var stdoutTask = process.StandardOutput.ReadToEndAsync();
                await process.WaitForExitAsync();
                return new ProcessResult(process.ExitCode, await stdoutTask, await stderrTask);
            }

            var reader = new WingetProgressReader(progress);
            reader.Report(WingetProgressReader.Preparing);
            var output = new StringBuilder();
            var readTask = ReadWithProgressAsync(process.StandardOutput, output, reader);
            var exitTask = process.WaitForExitAsync();
            var folder = Path.Combine(Path.GetTempPath(), "WinGet");
            while (await Task.WhenAny(exitTask, Task.Delay(1000)) != exitTask)
                await Task.Run(() => reader.CheckFolder(folder, packageId, started));
            await exitTask;
            // Si el instalador deja algo abierto que heredó la salida, el final no llega nunca: no se espera sin límite.
            await Task.WhenAny(Task.WhenAll(readTask, stderrTask), Task.Delay(5000));
            lock (output) return new ProcessResult(process.ExitCode, output.ToString(), stderrTask.IsCompletedSuccessfully ? stderrTask.Result : "");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException("No se ha encontrado winget.exe. Instala o actualiza 'App Installer' desde Microsoft Store.", ex);
        }
    }

    private static async Task ReadWithProgressAsync(StreamReader source, StringBuilder output, WingetProgressReader reader)
    {
        var buffer = new char[1024];
        try
        {
            int read;
            while ((read = await source.ReadAsync(buffer)) > 0)
            {
                lock (output) output.Append(buffer, 0, read);
                reader.Feed(buffer.AsSpan(0, read));
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException) { }
    }

    internal static List<PackageUpdate> ParseUpgradeTable(string output) => ReadTables(output)
        .Where(c => c.Length >= 4 && c[3].Length > 0)
        .Select(c => new PackageUpdate
        {
            Name = c[0], Id = c[1], InstalledVersion = c[2], AvailableVersion = c[3], Source = c.Length >= 5 ? c[^1] : "winget", IsSelected = true,
            Status = c[2] is "Unknown" or "Desconocido" ? "Versión desconocida" : "Disponible"
        })
        .DistinctBy(x => x.Id, StringComparer.OrdinalIgnoreCase).ToList();

    internal static List<SoftwareItem> ParseSearchTable(string output) => ReadTables(output)
        .Where(c => c.Length >= 3)
        .Select(c => new SoftwareItem { Name = c[0], Id = c[1], Version = c[2], Source = c.Length >= 4 ? c[^1] : "winget", Category = "Resultado de búsqueda", Description = c[1], Status = "Disponible" })
        .DistinctBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Take(100).ToList();

    internal static List<InstalledPackage> ParseInstalledTable(string output) => ReadTables(output)
        .Where(c => c.Length >= 3)
        .Select(c => new InstalledPackage { Name = c[0], Id = c[1], Version = c[2], Source = c.Length >= 4 ? c[^1] : "" })
        .DistinctBy(x => x.Id, StringComparer.OrdinalIgnoreCase).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>
    /// Lee las tablas de WinGet usando la posición de cada columna en la cabecera. Separar por espacios
    /// no sirve: hay celdas vacías (sin versión nueva, sin origen) y nombres e ID que contienen espacios.
    /// </summary>
    private static IEnumerable<string[]> ReadTables(string output)
    {
        // La animación de progreso se sobrescribe con \r: solo cuenta lo escrito después del último.
        var lines = output.Split('\n').Select(l => { l = l.TrimEnd('\r'); return l[(l.LastIndexOf('\r') + 1)..]; }).ToArray();
        int[]? starts = null;
        for (var i = 0; i < lines.Length; i++)
        {
            if (i + 1 < lines.Length && IsSeparator(lines[i + 1]))
            {
                starts = Regex.Matches(lines[i], @"\S+").Select(m => DisplayWidth(lines[i].AsSpan(0, m.Index))).ToArray();
                i++;
                continue;
            }
            if (starts is null || starts.Length < 3 || string.IsNullOrWhiteSpace(lines[i])) continue;
            if (SliceColumns(lines[i], starts) is { } cells && LooksLikePackageId(cells[1]) && cells[2].Length > 0) yield return cells;
        }
    }

    private static bool IsSeparator(string line) => line.Length >= 10 && line.Trim() is { Length: >= 10 } t && t.All(ch => ch == '-');

    /// <summary>Devuelve null si el texto cruza el límite de una columna: entonces es una frase, no una fila.</summary>
    private static string[]? SliceColumns(string line, int[] starts)
    {
        var cells = new StringBuilder[starts.Length];
        for (var i = 0; i < cells.Length; i++) cells[i] = new StringBuilder();
        int position = 0, column = 0;
        var previous = ' ';
        foreach (var rune in line.EnumerateRunes())
        {
            while (column + 1 < starts.Length && position >= starts[column + 1])
            {
                if (previous != ' ') return null;
                column++;
            }
            cells[column].Append(rune.ToString());
            previous = rune.Value == ' ' ? ' ' : 'x';
            position += RuneWidth(rune);
        }
        return cells.Select(c => c.ToString().Trim()).ToArray();
    }

    private static int DisplayWidth(ReadOnlySpan<char> text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes()) width += RuneWidth(rune);
        return width;
    }

    // Los caracteres de Asia oriental y los emojis ocupan dos celdas en la consola.
    private static int RuneWidth(Rune r) => r.Value is (>= 0x1100 and <= 0x115F) or (>= 0x2E80 and <= 0xA4CF) or (>= 0xAC00 and <= 0xD7A3)
        or (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE6F) or (>= 0xFF00 and <= 0xFF60) or (>= 0xFFE0 and <= 0xFFE6) or (>= 0x1F300 and <= 0x1FAFF) ? 2 : 1;

    private static bool LooksLikePackageId(string value) => value.Length >= 2 && value.Any(char.IsLetterOrDigit)
        && (!value.Contains(' ') || value.StartsWith(@"ARP\", StringComparison.OrdinalIgnoreCase) || value.StartsWith(@"MSIX\", StringComparison.OrdinalIgnoreCase));

    private sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);
}
