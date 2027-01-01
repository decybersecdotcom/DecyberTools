using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class SoftwareItem : INotifyPropertyChanged
{
    private bool _isSelected;
    private string _status = "Comprobando…";

    public string Name { get; init; } = "";
    public string Id { get; init; } = "";
    public string Category { get; init; } = "";
    public string Description { get; init; } = "";
    public string Version { get; init; } = "";
    public string Source { get; init; } = "winget";

    /// <summary>Página oficial de los programas que no están en WinGet. No se instalan solos: se abre la web.</summary>
    public string Website { get; init; } = "";
    /// <summary>Viene con Windows: la dirección abre su pantalla en Seguridad de Windows.</summary>
    public bool IsPartOfWindows => Website.StartsWith("windowsdefender:", StringComparison.Ordinal);

    public bool IsSelected
    {
        get => _isSelected;
        set { if (Website.Length > 0) value = false; if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanInstall)); } }
    }

    private string _installedVersion = "";
    public string InstalledVersion
    {
        get => _installedVersion;
        set { if (_installedVersion != value) { _installedVersion = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayVersion)); } }
    }

    public string DisplayVersion => InstalledVersion.Length > 0 ? InstalledVersion : Version;
    public bool CanInstall => Status is not ("Instalado" or "Protegido");

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
