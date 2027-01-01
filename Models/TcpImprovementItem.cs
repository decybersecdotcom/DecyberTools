namespace DecyberTools.Models;
public sealed class TcpImprovementItem
{
    public string Id { get; init; }="";
    public string Name { get; init; }="";
    public string Current { get; set; }="Sin analizar";
    public string Recommended { get; set; }="";
    public string Status { get; set; }="Sin analizar";
    public string Risk { get; init; }="Seguro";
    public string Description { get; init; }="";
    public string PendingValue { get; set; }="";
    public string DisplayTarget => string.IsNullOrWhiteSpace(PendingValue) ? Recommended : PendingValue;
}
