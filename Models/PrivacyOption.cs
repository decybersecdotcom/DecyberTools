using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class PrivacyOption : INotifyPropertyChanged
{
    private bool _isDesiredProtected;
    private bool _isCurrentlyProtected;
    private string _status = "Comprobando…";

    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Scope { get; init; } = "Usuario";
    public bool RequiresAdmin { get; init; }

    public bool IsDesiredProtected
    {
        get => _isDesiredProtected;
        set { if (_isDesiredProtected != value) { _isDesiredProtected = value; OnPropertyChanged(); } }
    }

    public bool IsCurrentlyProtected
    {
        get => _isCurrentlyProtected;
        set { if (_isCurrentlyProtected != value) { _isCurrentlyProtected = value; OnPropertyChanged(); } }
    }

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
