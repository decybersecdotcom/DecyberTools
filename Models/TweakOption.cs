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
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); NotifyState(); } }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set { if (_isFavorite != value) { _isFavorite = value; OnPropertyChanged(); } }
    }

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); NotifyState(); } }
    }

    private bool _canRestore;
    /// <summary>Hay copia del valor original. Si no la hay, al desactivar se pone el valor normal de Windows.</summary>
    public bool CanRestore
    {
        get => _canRestore;
        set { if (_canRestore != value) { _canRestore = value; OnPropertyChanged(); NotifyState(); } }
    }

    public bool IsApplied => Status == "Aplicado";

    /// <summary>Posición del interruptor. IsSelected significa "cambio pendiente de aplicar".</summary>
    public bool IsOn
    {
        get => IsApplied != IsSelected;
        set => IsSelected = value != IsApplied;
    }

    public bool CanToggle => IsSupported;
    public bool HasDescription => Description.Length > 0 && !Description.Equals(Name, StringComparison.OrdinalIgnoreCase);
    public string StateLabel => IsSelected ? "Pendiente" : IsApplied ? "Activado" : Status == "Sin aplicar" ? "Desactivado" : Status;
    public string Note => !IsSupported ? CompatibilityNote : IsApplied && !CanRestore ? "Ya estaba así: al desactivarlo se pone el valor normal de Windows" : "";

    private void NotifyState()
    {
        foreach (var name in new[] { nameof(IsApplied), nameof(IsOn), nameof(CanToggle), nameof(StateLabel), nameof(Note) }) OnPropertyChanged(name);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
