using System.Diagnostics;
using DecyberTools.Models;

namespace DecyberTools.Services;

public sealed class RepairService
{
    public List<RepairAction> CreateActions() =>
    [
        new() { Id="winget-sources", Name="Restablecer fuentes de WinGet", Description="Restablece las fuentes de WinGet y vuelve a actualizarlas.", Risk="Seguro" },
        new() { Id="network", Name="Restablecer red", Description="Reinicia Winsock y la pila TCP/IP. Puede requerir reiniciar Windows.", Risk="Avanzado", RequiresRestart=true },
        new() { Id="system", Name="Reparar imagen y archivos de Windows", Description="Ejecuta DISM /RestoreHealth y después SFC /scannow.", Risk="Seguro" },
        new() { Id="dns", Name="Vaciar caché DNS", Description="Ejecuta ipconfig /flushdns.", Risk="Seguro" },
        new() { Id="store", Name="Restablecer Microsoft Store", Description="Ejecuta WSReset para limpiar la caché de Microsoft Store.", Risk="Seguro" }
    ];

    public async Task<(bool Success, string Message)> RunAsync(string id)
    {
        return id switch
        {
            "winget-sources" => await RunElevatedAsync("cmd.exe", "/c winget source reset --force && winget source update"),
            "network" => await RunElevatedAsync("cmd.exe", "/c netsh winsock reset && netsh int ip reset"),
            "system" => await RunElevatedAsync("cmd.exe", "/c DISM /Online /Cleanup-Image /RestoreHealth && sfc /scannow"),
            "dns" => await RunElevatedAsync("cmd.exe", "/c ipconfig /flushdns"),
            "store" => await RunNormalAsync("wsreset.exe", ""),
            _ => (false, "Acción de reparación desconocida.")
        };
    }

    private static async Task<(bool Success, string Message)> RunElevatedAsync(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo { FileName=file, Arguments=args, UseShellExecute=true, Verb="runas" };
            using var p = Process.Start(psi)!; await p.WaitForExitAsync();
            return p.ExitCode == 0 ? (true, "Operación completada correctamente.") : (false, $"La operación terminó con código {p.ExitCode}.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return (false, "Operación cancelada en UAC."); }
        catch (Exception ex) { return (false, ex.Message); }
    }

    private static async Task<(bool Success, string Message)> RunNormalAsync(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo { FileName=file, Arguments=args, UseShellExecute=true };
            using var p = Process.Start(psi)!; await p.WaitForExitAsync();
            return p.ExitCode == 0 ? (true, "Operación completada correctamente.") : (false, $"La operación terminó con código {p.ExitCode}.");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
