using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class InstalledPackage : INotifyPropertyChanged
{
    private bool _isSelected;
    public string Name { get; init; } = "";
    public string Id { get; init; } = "";
    public string Version { get; init; } = "";
    public string Source { get; init; } = "";
    public string Status { get; set; } = "Instalado";
    public bool CanUninstall => Status != "Protegido";
    public string SourceLabel => Source switch { "winget" => "WinGet", "msstore" => "Store", "" => "Windows", _ => Source };
    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
