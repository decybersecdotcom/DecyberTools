using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;
using Microsoft.Win32;

namespace DecyberTools.Services;

public sealed class WindowsImprovementService
{
    public async Task<string> AnalyzeAsync(string id) => id switch
    {
        "network" => await PS(@"$a=netsh interface tcp show global|Out-String;$n=Get-NetAdapter|? Status -eq 'Up'|select Name,InterfaceDescription,LinkSpeed|ft -AutoSize|Out-String;$a+[Environment]::NewLine+'Adaptadores activos:'+[Environment]::NewLine+$n"),
        "storage" => await PS(@"$t=fsutil behavior query DisableDeleteNotify|Out-String;$d=Get-PhysicalDisk|select FriendlyName,MediaType,BusType,HealthStatus,@{N='SizeGB';E={[math]::Round($_.Size/1GB,1)}}|ft -AutoSize|Out-String;$v=Get-Volume|? DriveLetter|select DriveLetter,FileSystemLabel,FileSystem,@{N='FreeGB';E={[math]::Round($_.SizeRemaining/1GB,1)}},@{N='SizeGB';E={[math]::Round($_.Size/1GB,1)}}|ft -AutoSize|Out-String;'TRIM:'+[Environment]::NewLine+$t+[Environment]::NewLine+'Discos:'+[Environment]::NewLine+$d+[Environment]::NewLine+'Volúmenes:'+[Environment]::NewLine+$v"),
        "power" => await PS(@"powercfg /getactivescheme; ''; powercfg /list"),
        "startup" => await PS(@"Get-CimInstance Win32_StartupCommand|sort Name,Command -Unique|%{$_.Name;'    '+$_.Command}"),
        _ => "Módulo desconocido."
    };

    public async Task<(bool Success,string Message)> ApplyTcpSettingAsync(string id, string value)
    {
        string? cmd = id switch
        {
            "autotuning" => value.ToLowerInvariant() switch
            {
                "normal" => "netsh interface tcp set global autotuninglevel=normal",
                "disabled" or "desactivado" => "netsh interface tcp set global autotuninglevel=disabled",
                "restricted" or "restringido" => "netsh interface tcp set global autotuninglevel=restricted",
                "highlyrestricted" => "netsh interface tcp set global autotuninglevel=highlyrestricted",
                "experimental" => "netsh interface tcp set global autotuninglevel=experimental",
                _ => null
            },
            "rss" => value.ToLowerInvariant() switch
            {
                "activado" or "enabled" => "netsh interface tcp set global rss=enabled",
                "desactivado" or "disabled" => "netsh interface tcp set global rss=disabled",
                _ => null
            },
            "ecn" => value.ToLowerInvariant() switch
            {
                "activado" or "enabled" => "netsh interface tcp set global ecncapability=enabled",
                "desactivado" or "disabled" => "netsh interface tcp set global ecncapability=disabled",
                "predeterminado" or "default" => "netsh interface tcp set global ecncapability=default",
                _ => null
            },
            _ => null
        };
        if(cmd is null) return (false,"Este ajuste todavía no admite aplicación automática o el valor no es válido.");
        return await Elevated(cmd);
    }

    public async Task<(bool Success,string Message)> ApplyAsync(string action) => action switch
    {
        "network-restore" => await Elevated("netsh interface tcp set global autotuninglevel=normal & netsh interface tcp set global rss=enabled & netsh interface tcp set global ecncapability=default"),
        "power-balanced" => await Elevated("powercfg /setactive SCHEME_BALANCED"),
        "power-high" => await Elevated("powercfg /setactive SCHEME_MIN"),
        "trim" => await Elevated("fsutil behavior set DisableDeleteNotify 0"),
        "flushdns" => await Elevated("ipconfig /flushdns"),
        _ => (false,"Este módulo es solo de análisis por ahora.")
    };


    private static IPInterfaceProperties? ActiveInterface() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .Select(n => n.GetIPProperties()).FirstOrDefault(p => p.GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any)));

    public string ActiveMtu()
    {
        try { return ActiveInterface()?.GetIPv4Properties()?.Mtu.ToString() ?? "No detectado"; }
        catch (NetworkInformationException) { return "No detectado"; }
    }

    public string ActiveDns() => ActiveInterface()?.DnsAddresses.Select(a => a.ToString()).Take(2).ToArray() is { Length: > 0 } dns ? string.Join(", ", dns) : "No detectado";

    private const string ClassicMenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

    public bool IsClassicContextMenu()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ClassicMenuKey + @"\InprocServer32");
        return key is not null;
    }

    // Es una clave del usuario: no necesita permisos, y elevarla podría escribirla en la cuenta del administrador.
    public (bool Success, string Message) SetClassicContextMenu(bool classic)
    {
        try
        {
            if (classic) { using var key = Registry.CurrentUser.CreateSubKey(ClassicMenuKey + @"\InprocServer32"); key.SetValue("", ""); }
            else Registry.CurrentUser.DeleteSubKeyTree(ClassicMenuKey, false);
            return (true, (classic ? "Menú contextual clásico activado." : "Menú contextual moderno restaurado.") + " Reinicia Explorer para verlo.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException) { return (false, "Windows no permite cambiar esta clave."); }
    }

    // Sin elevar: un Explorer abierto desde un proceso de administrador se queda con esos permisos.
    public async Task<(bool Success, string Message)> RestartExplorerAsync()
    {
        try
        {
            var session = Process.GetCurrentProcess().SessionId;
            foreach (var process in Process.GetProcessesByName("explorer").Where(x => x.SessionId == session)) { process.Kill(); await process.WaitForExitAsync(); }
            await Task.Delay(1500);
            if (!Process.GetProcessesByName("explorer").Any(x => x.SessionId == session)) Process.Start("explorer.exe");
            return (true, "Explorer reiniciado.");
        }
        catch (Exception ex) { return (false, "No se pudo reiniciar Explorer: " + ex.Message); }
    }

    public async Task<string> AnalyzeStartupAsync() => await AnalyzeAsync("startup");

    public async Task<string> AnalyzeStorageAsync() => await AnalyzeAsync("storage");

    public async Task<string> AnalyzePowerAsync() => await AnalyzeAsync("power");

    private static async Task<string> PS(string command)
    {
        var p=new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoProfile -ExecutionPolicy Bypass -Command "+Q("[Console]::OutputEncoding=[Text.Encoding]::UTF8;"+command),UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        using var pr=Process.Start(p)!;var o=pr.StandardOutput.ReadToEndAsync();var e=pr.StandardError.ReadToEndAsync();await pr.WaitForExitAsync();return ((await o)+(await e)).Trim();
    }
    private static async Task<(bool Success,string Message)> Elevated(string cmd)
    {
        try{var p=new ProcessStartInfo{FileName="cmd.exe",Arguments="/c "+cmd,UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};using var pr=Process.Start(p)!;await pr.WaitForExitAsync();return pr.ExitCode==0?(true,"Operación completada."):(false,$"Windows devolvió {pr.ExitCode}.");}
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){return(false,"Operación cancelada en UAC.");}
        catch(Exception ex){return(false,ex.Message);}
    }
    private static string Q(string s)=>"\""+s.Replace("\"","\\\"")+"\"";
}
