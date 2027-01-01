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
    private string _status = "Instalado";
    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); OnPropertyChanged(nameof(Label)); OnPropertyChanged(nameof(CanUninstall)); } }
    }
    public bool CanUninstall => Status != "Protegido";

    /// <summary>Solo en las que vienen con Windows: si hace falta y para qué sirve.</summary>
    public string Level { get; init; } = "";
    public string Note { get; init; } = "";
    public string Label => Level.Length > 0 && (Status is "Instalado" or "Protegido") ? Level : Status;
    public string Subtitle => Note.Length > 0 ? Note : Id;
    public string SourceLabel => Source switch { "winget" => "WinGet", "msstore" => "Store", "" => "Windows", _ => Source };
    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
