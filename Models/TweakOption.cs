using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class TweakOption : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _isFavorite;
    private string _status = "Comprobando…";

    public string Id { get; init; } = "";
    public string Category { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Risk { get; init; } = "Recomendado";
    public string Scope { get; init; } = "Usuario";
    public bool RequiresAdmin { get; init; }
    public bool RequiresRestart { get; init; }
    public bool IsSupported { get; init; } = true;
    public string CompatibilityNote { get; init; } = "";

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set { if (_isFavorite != value) { _isFavorite = value; OnPropertyChanged(); } }
    }

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
