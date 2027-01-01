using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class TcpImprovementItem : INotifyPropertyChanged
{
    public const string NoChange = "Sin cambios";
    private string _current = "Sin analizar";
    private string _status = "Sin analizar";
    private string _pendingValue = "";

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Recommended { get; init; } = "";
    public string Risk { get; init; } = "Seguro";
    public string[] Options { get; init; } = [];
    public bool IsEditable => Options.Length > 0;

    public string Current { get => _current; set { _current = value; Changed(); } }
    public string Status { get => _status; set { _status = value; Changed(); } }
    public string PendingValue { get => _pendingValue; set { _pendingValue = value; Changed(); Changed(nameof(Choice)); } }

    /// <summary>Valor elegido en el desplegable.</summary>
    public string Choice
    {
        get => PendingValue.Length == 0 ? NoChange : PendingValue;
        set => PendingValue = value is null or NoChange ? "" : value;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
