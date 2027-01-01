namespace DecyberTools.Models;

public sealed class HistoryEntry
{
    public DateTime Date { get; init; }
    public string Action { get; init; } = "";
    public string Name { get; init; } = "";
    public string Id { get; init; } = "";
    public string Result { get; init; } = "";
    public string Details { get; init; } = "";
}
