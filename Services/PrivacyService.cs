using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using DecyberTools.Models;

namespace DecyberTools.Services;

public sealed class PrivacyService
{
    private readonly string _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DecyberTools");
    private string BackupPath => Path.Combine(_folder, "privacy-backup.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public List<PrivacyOption> CreateOptions() =>
    [
        new() { Key="optional-diagnostics", Name="Datos de diagnóstico opcionales", Description="Limita Windows al nivel de datos de diagnóstico requeridos; no intenta desactivar los datos requeridos para seguridad y mantenimiento.", Scope="Equipo", RequiresAdmin=true },
        new() { Key="tailored-experiences", Name="Ofertas / experiencias personalizadas", Description="Impide que Windows use datos de diagnóstico para personalizar consejos, recomendaciones y ofertas.", Scope="Usuario" },
        new() { Key="advertising-id", Name="ID de publicidad", Description="Impide que las aplicaciones usen el identificador de publicidad de Windows para personalización.", Scope="Usuario" },
        new() { Key="activity-history", Name="Carga del historial de actividad", Description="Impide publicar y cargar actividades del usuario mediante las directivas de Windows.", Scope="Equipo", RequiresAdmin=true },
        new() { Key="online-speech", Name="Reconocimiento de voz en línea", Description="Desactiva el consentimiento del reconocimiento de voz en línea para el usuario actual.", Scope="Usuario" },
        new() { Key="inking-typing", Name="Personalización de escritura y entrada", Description="Desactiva la personalización local vinculada a entrada manuscrita y escritura para el usuario actual.", Scope="Usuario" }
    ];

    public void Refresh(IEnumerable<PrivacyOption> options)
    {
        foreach (var o in options)
        {
            o.IsCurrentlyProtected = IsProtected(o.Key);
            o.IsDesiredProtected = o.IsCurrentlyProtected;
            o.Status = o.IsCurrentlyProtected ? "Protegido" : "Activo";
        }
    }

    public async Task<(bool Success, string Message)> ApplyAsync(IEnumerable<PrivacyOption> options)
    {
        var backup = LoadBackup();
        var adminCommands = new List<string>();
        try
        {
            foreach (var o in options)
            {
                SaveOriginalIfNeeded(backup, o.Key);
                switch (o.Key)
                {
                    case "optional-diagnostics":
                        adminCommands.Add(o.IsDesiredProtected
                            ? "reg add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection\" /v AllowTelemetry /t REG_DWORD /d 1 /f"
                            : BuildRestoreCommand(backup, o.Key, 0));
                        break;
                    case "tailored-experiences":
                        SetUserDword(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", o.IsDesiredProtected ? 0 : 1);
                        break;
                    case "advertising-id":
                        SetUserDword(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", o.IsDesiredProtected ? 0 : 1);
                        break;
                    case "activity-history":
                        if (o.IsDesiredProtected)
                        {
                            adminCommands.Add("reg add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\" /v PublishUserActivities /t REG_DWORD /d 0 /f");
                            adminCommands.Add("reg add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\" /v UploadUserActivities /t REG_DWORD /d 0 /f");
                        }
                        else
                        {
                            adminCommands.Add(BuildRestoreCommand(backup, o.Key, 0));
                            adminCommands.Add(BuildRestoreCommand(backup, o.Key, 1));
                        }
                        break;
                    case "online-speech":
                        SetUserDword(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", o.IsDesiredProtected ? 0 : 1);
                        break;
                    case "inking-typing":
                        SetUserDword(@"Software\Microsoft\Input\TIPC", "Enabled", o.IsDesiredProtected ? 0 : 1);
                        break;
                }
            }
            SaveBackup(backup);
            if (adminCommands.Count > 0)
            {
                var elevated = await RunElevatedCommandsAsync(adminCommands);
                if (!elevated.Success) return elevated;
            }
            Refresh(options);
            return (true, "Configuración de privacidad aplicada correctamente.");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public async Task<(bool Success, string Message)> RestoreOriginalAsync(IEnumerable<PrivacyOption> options)
    {
        var backup = LoadBackup();
        if (backup.Count == 0) return (false, "No hay una copia de valores originales guardada todavía.");
        var admin = new List<string>();
        foreach (var o in options)
        {
            if (!backup.TryGetValue(o.Key, out var records)) continue;
            for (var i = 0; i < records.Count; i++)
            {
                var r = records[i];
                if (r.Hive == "HKLM") admin.Add(BuildRegRestore(r));
                else RestoreUser(r);
            }
        }
        if (admin.Count > 0)
        {
            var result = await RunElevatedCommandsAsync(admin);
            if (!result.Success) return result;
        }
        Refresh(options);
        return (true, "Se han restaurado los valores originales guardados.");
    }

    private bool IsProtected(string key) => key switch
    {
        "optional-diagnostics" => ReadDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry") is int v && v <= 1,
        "tailored-experiences" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled") is int v && v == 0,
        "advertising-id" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled") is int v && v == 0,
        "activity-history" => ReadDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities") is int p && p == 0 && ReadDword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities") is int u && u == 0,
        "online-speech" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted") is int v && v == 0,
        "inking-typing" => ReadDword(Registry.CurrentUser, @"Software\Microsoft\Input\TIPC", "Enabled") is int v && v == 0,
        _ => false
    };

    private void SaveOriginalIfNeeded(Dictionary<string,List<RegistryBackup>> backup, string key)
    {
        if (backup.ContainsKey(key)) return;
        backup[key] = key switch
        {
            "optional-diagnostics" => [Capture("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry")],
            "tailored-experiences" => [Capture("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled")],
            "advertising-id" => [Capture("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled")],
            "activity-history" => [Capture("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities"), Capture("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities")],
            "online-speech" => [Capture("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted")],
            "inking-typing" => [Capture("HKCU", @"Software\Microsoft\Input\TIPC", "Enabled")],
            _ => []
        };
    }

    private static RegistryBackup Capture(string hive, string path, string name)
    {
        var root = hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
        using var k = root.OpenSubKey(path);
        var value = k?.GetValue(name);
        return new RegistryBackup { Hive=hive, Path=path, Name=name, Existed=value is not null, Dword=value is int i ? i : null };
    }

    private static int? ReadDword(RegistryKey root, string path, string name)
    { using var k = root.OpenSubKey(path); return k?.GetValue(name) as int?; }

    private static void SetUserDword(string path, string name, int value)
    { using var k = Registry.CurrentUser.CreateSubKey(path, true); k.SetValue(name, value, RegistryValueKind.DWord); }

    private static void RestoreUser(RegistryBackup r)
    {
        using var k = Registry.CurrentUser.CreateSubKey(r.Path, true);
        if (!r.Existed) k.DeleteValue(r.Name, false); else k.SetValue(r.Name, r.Dword ?? 0, RegistryValueKind.DWord);
    }

    private string BuildRestoreCommand(Dictionary<string,List<RegistryBackup>> backup, string key, int index)
    {
        if (!backup.TryGetValue(key, out var list) || index >= list.Count) return "rem no backup";
        return BuildRegRestore(list[index]);
    }

    private static string BuildRegRestore(RegistryBackup r)
    {
        var full = $"{r.Hive}\\{r.Path}";
        return r.Existed
            ? $"reg add \"{full}\" /v \"{r.Name}\" /t REG_DWORD /d {r.Dword ?? 0} /f"
            : $"reg delete \"{full}\" /v \"{r.Name}\" /f";
    }

    private async Task<(bool Success,string Message)> RunElevatedCommandsAsync(IEnumerable<string> commands)
    {
        Directory.CreateDirectory(_folder);
        var cmdPath = Path.Combine(_folder, "privacy-admin.cmd");
        await File.WriteAllTextAsync(cmdPath, "@echo off\r\n" + string.Join("\r\n", commands) + "\r\nexit /b %errorlevel%\r\n");
        try
        {
            var psi = new ProcessStartInfo { FileName=cmdPath, UseShellExecute=true, Verb="runas", WorkingDirectory=_folder, WindowStyle=ProcessWindowStyle.Hidden };
            using var p = Process.Start(psi)!;
            await p.WaitForExitAsync();
            return p.ExitCode == 0 ? (true,"OK") : (false,$"La operación elevada terminó con código {p.ExitCode}.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return (false,"Operación cancelada en la solicitud UAC."); }
        finally { try { File.Delete(cmdPath); } catch { } }
    }

    private Dictionary<string,List<RegistryBackup>> LoadBackup()
    {
        try { return File.Exists(BackupPath) ? JsonSerializer.Deserialize<Dictionary<string,List<RegistryBackup>>>(File.ReadAllText(BackupPath)) ?? [] : []; }
        catch { return []; }
    }
    private void SaveBackup(Dictionary<string,List<RegistryBackup>> data)
    { Directory.CreateDirectory(_folder); File.WriteAllText(BackupPath, JsonSerializer.Serialize(data, JsonOptions)); }

    public sealed class RegistryBackup
    {
        public string Hive { get; set; } = "";
        public string Path { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Existed { get; set; }
        public int? Dword { get; set; }
    }
}
