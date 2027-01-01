using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using DecyberTools.Controls;
using DecyberTools.Services;

namespace DecyberTools;

// Desinstalación con ayuda cuando WinGet no puede.
public partial class MainWindow
{
    private async Task<(bool Success, string Output)> UninstallWithHelpAsync(string title, int count, Action<string> setStatus, string id, string name, string source = "winget")
    {
        var program = await Task.Run(() => ProgramUninstaller.Find(id, name));
        if (program is not null)
        {
            var running = await Task.Run(() => ProgramUninstaller.GetRunning(program));
            if (running.Count > 0)
            {
                if (!Dialogs.Confirm(this, $"{name} está abierto, aunque quizá solo se vea junto al reloj. Hay que cerrarlo para poder desinstalarlo.\n\nGuarda antes lo que tengas a medias.", $"Cerrar {name}", "Cerrar y seguir"))
                {
                    running.ForEach(p => p.Dispose());
                    return (false, "Cancelado: el programa estaba abierto.");
                }
                setStatus("Cerrando el programa");
                await ProgramUninstaller.CloseAsync(running);
            }
        }

        var result = await TrackAsync(title, count, setStatus, p => { p.Report(new("Desinstalando")); return _winget.UninstallAsync(id, true, source); });
        // Que WinGet diga que ha terminado no siempre significa que el programa se haya ido.
        if (result.Success && (program is null || await ProgramUninstaller.WaitUntilGoneAsync(program, 20))) return result;
        if (result.Output.Contains("UAC", StringComparison.Ordinal)) return result;
        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {name}: WinGet no lo ha desinstalado. {result.Output}");

        if (program is not null && program.Command.Length > 0
            && Dialogs.Confirm(this, $"La desinstalación automática de {name} ha fallado.\n\nPuedes probar con el desinstalador del propio programa. Si abre una ventana, sigue sus pasos.", "No se ha podido desinstalar", "Abrir su desinstalador"))
        {
            try
            {
                await TrackAsync(title, count, setStatus, async p => { p.Report(new("Esperando a su desinstalador")); await ProgramUninstaller.RunOwnAsync(program); return (true, ""); });
                var gone = await ProgramUninstaller.WaitUntilGoneAsync(program, 10)
                    || (Dialogs.Confirm(this, $"{name} sigue en la lista de Windows. Si su desinstalador aún está abierto, termínalo y pulsa «Comprobar».", "¿Ha terminado?", "Comprobar") && await ProgramUninstaller.WaitUntilGoneAsync(program, 5));
                if (gone) return (true, "Desinstalado con el desinstalador del propio programa.");
            }
            catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
            {
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {name}: {ex.Message}");
            }
        }

        if (Dialogs.Confirm(this, $"{name} sigue instalado.\n\nPuedes quitarlo desde la lista de aplicaciones de Windows: búscalo, pulsa los tres puntos y elige «Desinstalar».", "No se ha podido desinstalar", "Abrir la lista de Windows"))
            Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true })?.Dispose();
        return (false, "El programa sigue instalado." + Environment.NewLine + result.Output);
    }

    /// <summary>Quita la versión instalada y pone la nueva.</summary>
    private async Task<(bool Success, string Output)> ReinstallWithHelpAsync(string title, int count, Action<string> setStatus, string id, string name, bool silent)
    {
        var removed = await UninstallWithHelpAsync(title, count, setStatus, id, name);
        if (!removed.Success) return (false, "No se pudo retirar la versión anterior." + Environment.NewLine + removed.Output);
        var installed = await TrackAsync(title, count, setStatus, p => _winget.InstallAsync(id, silent, p));
        if (installed.Success) return (true, "Versión anterior retirada y nueva instalada.");
        Dialogs.Info(this, $"La versión anterior de {name} se ha quitado, pero la nueva no se ha podido instalar. Búscala en «Instalar» y vuelve a intentarlo.", "Falta instalar la versión nueva");
        return (false, "La versión anterior se retiró, pero falló la instalación nueva." + Environment.NewLine + installed.Output);
    }
}
