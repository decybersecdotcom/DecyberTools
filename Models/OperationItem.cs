using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class OperationItem : INotifyPropertyChanged
{
    private string _status = "En espera";
    public string Type { get; init; } = "";
    public string Name { get; init; } = "";
    public string Id { get; init; } = "";
    public DateTime CreatedAt { get; init; } = DateTime.Now;

    public string Status
    {
        get => _status;
        set { if (_status != value) { _status = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
