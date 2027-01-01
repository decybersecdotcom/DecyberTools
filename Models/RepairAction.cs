namespace DecyberTools.Models;

public sealed class RepairAction
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Risk { get; init; } = "Seguro";
    public bool RequiresRestart { get; init; }
}
