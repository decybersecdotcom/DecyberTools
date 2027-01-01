using System.Diagnostics;
using System.Windows;
using DecyberTools.Controls;
using DecyberTools.Services;

namespace DecyberTools;

// Actualización de la propia aplicación desde GitHub.
public partial class MainWindow
{
    private AppUpdate? _appUpdate;
    private string? _appSetup;
    private bool _checkingApp, _updatingApp;

    /// <param name="manual">Lo ha pedido el usuario: se le cuenta también que no hay nada nuevo o que ha fallado.</param>
    private async Task CheckAppUpdateAsync(bool manual)
    {
        if (_checkingApp || _updatingApp) return;
        _checkingApp = true;
        CheckAppUpdateButton.IsEnabled = false;
        try
        {
            if (manual) AppUpdateStatusText.Text = "Buscando…";
            _appUpdate = await AppUpdateService.CheckAsync();
            if (_appUpdate is null) { AppUpdateStatusText.Text = "Tienes la última versión."; return; }
            var name = $"Decyber Tools {_appUpdate.Version}";
            if (AppUpdateService.IsInstalled)
            {
                _appSetup = await AppUpdateService.DownloadAsync(_appUpdate, new Progress<int>(p => { if (_checkingApp) AppUpdateStatusText.Text = $"Descargando {name}: {p} %"; }));
                UpdateBannerDetail.Text = "Se cerrará, se actualizará y se volverá a abrir. Windows pedirá permiso de administrador.";
                UpdateBannerButton.Content = "Reiniciar y actualizar";
            }
            else
            {
                UpdateBannerDetail.Text = "Esta copia no está instalada, así que no se actualiza sola. Descarga la nueva o usa el instalador.";
                UpdateBannerButton.Content = "Abrir la descarga";
            }
            UpdateBannerTitle.Text = $"{name} está disponible";
            AppUpdateStatusText.Text = $"{name} está disponible.";
            UpdateBanner.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            App.WriteLog("Actualización de la aplicación: " + ex);
            AppUpdateStatusText.Text = manual ? "No se ha podido comprobar. Revisa la conexión a Internet e inténtalo de nuevo." : "";
        }
        finally { _checkingApp = false; CheckAppUpdateButton.IsEnabled = true; }
    }

    private async void CheckAppUpdateButton_Click(object sender, RoutedEventArgs e) => await CheckAppUpdateAsync(true);
    private void UpdateBannerLater_Click(object sender, RoutedEventArgs e) => UpdateBanner.Visibility = Visibility.Collapsed;

    private async void UpdateBannerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_appUpdate is null || _busy || _updatingApp) return;
        if (_appSetup is null) { Process.Start(new ProcessStartInfo(_appUpdate.PageUrl) { UseShellExecute = true })?.Dispose(); return; }
        _updatingApp = true;
        SetBusy(true, "Actualizando Decyber Tools…");
        try
        {
            await AppUpdateService.RunInstallerAsync(_appSetup, _appUpdate);
            StatusText.Text = "Decyber Tools no se ha actualizado.";
            Dialogs.Info(this, "La actualización no se ha completado. Si no diste permiso de administrador, pulsa otra vez «Reiniciar y actualizar».", "No se ha actualizado");
        }
        catch (Exception ex)
        {
            App.WriteLog("Actualización de la aplicación: " + ex);
            StatusText.Text = "Decyber Tools no se ha actualizado.";
            Dialogs.Info(this, ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } ? "No has dado permiso de administrador." : ex.Message, "No se ha actualizado");
        }
        finally { _updatingApp = false; SetBusy(false); }
    }
}
