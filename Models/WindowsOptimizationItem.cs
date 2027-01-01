using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DecyberTools.Models;

public sealed class WindowsOptimizationItem : INotifyPropertyChanged
{
    private string _current="Sin analizar";
    private string _status="Sin analizar";
    public string Id { get; init; }="";
    public string Category { get; init; }="";
    public string Name { get; init; }="";
    public string Description { get; init; }="";
    public string Recommended { get; init; }="";
    public string Risk { get; init; }="Seguro";
    public bool IsReversible { get; init; }
    public bool CanRestore => IsReversible && Status == "Aplicado";
    public bool CanApply => Status is not ("Aplicado" or "Correcto");
    public string ActionLabel { get; init; } = "Aplicar";
    public string Current { get=>_current; set { _current=value; Changed(); } }
    public string Status { get=>_status; set { _status=value; Changed(); Changed(nameof(CanRestore)); Changed(nameof(CanApply)); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName]string? n=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(n));
}
