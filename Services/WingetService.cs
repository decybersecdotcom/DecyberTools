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

    public async Task<(bool Success, string Output)> UpgradeAsync(PackageUpdate package, bool silent)
    {
        var silentArg = silent ? " --silent" : "";
        var args = $"upgrade --id {Quote(package.Id)} --exact{silentArg} --accept-source-agreements --accept-package-agreements --disable-interactivity";
        var result = await RunAsync(args);
        if (result.ExitCode == 0) return (true, Combine(result));
        var output = Combine(result);
        if (output.Contains("0x80073d28", StringComparison.OrdinalIgnoreCase))
            return await RunElevatedWingetAsync(args, "Actualización");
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

    public async Task<(bool Success, string Output)> MigratePackageAsync(string id, bool silent)
    {
        var u = await UninstallAsync(id, silent);
        if (!u.Success) return (false, "No se pudo retirar la versión anterior." + Environment.NewLine + u.Output);
        var i = await InstallAsync(id, silent);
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

    public async Task<HashSet<string>> GetInstalledIdsAsync(IEnumerable<string> ids)
    {
        var wanted = ids.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
                foreach (var id in EnumeratePackageIdentifiers(doc.RootElement))
                    if (wanted.Contains(id)) installed.Add(id);
                return installed;
            }

            // Fallback para sistemas donde `winget export` no esté disponible.
            foreach (var id in wanted)
                if (await IsInstalledAsync(id)) installed.Add(id);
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

    private static IEnumerable<string> EnumeratePackageIdentifiers(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals("PackageIdentifier") && property.Value.ValueKind == JsonValueKind.String)
                {
                    var value = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) yield return value;
                }
                foreach (var nested in EnumeratePackageIdentifiers(property.Value)) yield return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                foreach (var nested in EnumeratePackageIdentifiers(item)) yield return nested;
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

    public async Task<string> ShowPackageAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "";
        var result = await RunAsync($"show --id {Quote(id)} --exact --accept-source-agreements --disable-interactivity");
        var output = Combine(result);
        return string.IsNullOrWhiteSpace(output) ? $"No se pudieron obtener detalles de {id}." : output;
    }

    public async Task<(bool Success, string Output)> InstallAsync(string id, bool silent)
    {
        var silentArg = silent ? " --silent" : "";
        var args = $"install --id {Quote(id)} --exact{silentArg} --accept-source-agreements --accept-package-agreements --disable-interactivity";
        var result = await RunAsync(args);
        return (result.ExitCode == 0, Combine(result));
    }

    public static bool IsProtectedPackage(string id) => ProtectedPackageIds.Contains(id);

    private static readonly HashSet<string> ProtectedPackageIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.Edge"
    };

    public async Task<(bool Success, string Output)> UninstallAsync(string id, bool silent)
    {
        if (IsProtectedPackage(id))
            return (false, "Componente protegido de Windows: esta aplicación no se desinstala desde Decyber Tools.");

        var silentArg = silent ? " --silent" : "";
        var args = $"uninstall --id {Quote(id)} --exact --source winget{silentArg} --accept-source-agreements --disable-interactivity";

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

    private static string Combine(ProcessResult result) => (result.StdOut + Environment.NewLine + result.StdErr).Trim();
    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static async Task<ProcessResult> RunAsync(string arguments)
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
            process.Start();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return new ProcessResult(process.ExitCode, await stdoutTask, await stderrTask);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException("No se ha encontrado winget.exe. Instala o actualiza 'App Installer' desde Microsoft Store.", ex);
        }
    }

    internal static List<PackageUpdate> ParseUpgradeTable(string output)
    {
        var rows = GetTableRows(output);
        var packages = new List<PackageUpdate>();
        foreach (var line in rows)
        {
            var cells = SplitColumns(line);
            if (cells.Length < 4) continue;
            var name = cells[0]; var id = cells[1]; var installed = cells[2]; var available = cells[3];
            var source = cells.Length >= 5 ? cells[^1] : "winget";
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(available) || !LooksLikePackageId(id)) continue;
            packages.Add(new PackageUpdate
            {
                Name = name, Id = id, InstalledVersion = installed, AvailableVersion = available, Source = source, IsSelected = true,
                Status = installed.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || installed.Equals("Desconocido", StringComparison.OrdinalIgnoreCase) ? "Versión desconocida" : "Disponible"
            });
        }
        return packages.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }

    internal static List<SoftwareItem> ParseSearchTable(string output)
    {
        var rows = GetTableRows(output); var items = new List<SoftwareItem>();
        foreach (var line in rows)
        {
            var cells = SplitColumns(line); if (cells.Length < 3) continue;
            var id = cells[1]; if (!LooksLikePackageId(id)) continue;
            items.Add(new SoftwareItem { Name = cells[0], Id = id, Version = cells[2], Source = cells.Length >= 4 ? cells[^1] : "winget", Category = "Resultado de búsqueda", Status = "Disponible", IsSelected = false });
        }
        return items.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(100).ToList();
    }

    internal static List<InstalledPackage> ParseInstalledTable(string output)
    {
        var rows = GetTableRows(output); var items = new List<InstalledPackage>();
        foreach (var line in rows)
        {
            var cells = SplitColumns(line); if (cells.Length < 3) continue;
            var id = cells[1]; if (!LooksLikePackageId(id)) continue;
            items.Add(new InstalledPackage { Name = cells[0], Id = id, Version = cells[2], Source = cells.Length >= 4 ? cells[^1] : "" });
        }
        return items.GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(x => x.Name).ToList();
    }

    private static IEnumerable<string> GetTableRows(string output)
    {
        var lines = output.Replace("\r", "").Split('\n');
        var separatorIndex = Array.FindIndex(lines, line => Regex.IsMatch(line.Trim(), @"^-{10,}(\s+-{2,})*$"));
        if (separatorIndex < 0) separatorIndex = Array.FindIndex(lines, line => line.Count(ch => ch == '-') >= 10 && line.Trim().All(ch => ch == '-' || char.IsWhiteSpace(ch)));
        if (separatorIndex < 0) yield break;
        for (var i = separatorIndex + 1; i < lines.Length; i++)
        {
            var line = lines[i]; if (string.IsNullOrWhiteSpace(line)) continue; var trimmed = line.Trim();
            if (trimmed.All(ch => ch == '-' || char.IsWhiteSpace(ch))) continue;
            if (Regex.IsMatch(trimmed, @"^\d+\s+upgrades?\s+available", RegexOptions.IgnoreCase)) continue;
            if (trimmed.Contains("actualizaciones disponibles", StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.Contains("packages have version numbers", StringComparison.OrdinalIgnoreCase)) continue;
            if (trimmed.Contains("paquetes tienen números de versión", StringComparison.OrdinalIgnoreCase)) continue;
            yield return line.TrimEnd();
        }
    }

    private static string[] SplitColumns(string line) => Regex.Split(line.Trim(), @"\s{2,}").Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
    private static bool LooksLikePackageId(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < 2 || value.Contains(' ')) return false;
        var v=value.Trim().Trim('(',')','[',']');
        string[] headers=["Id","Nombre","Name","Versión","Version","Origen","Source"];
        if (headers.Any(h => v.Equals(h,StringComparison.OrdinalIgnoreCase))) return false;
        return v.Any(char.IsLetterOrDigit);
    }
    private sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);
}
