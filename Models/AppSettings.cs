namespace DecyberTools.Models;

public sealed class AppSettings
{
    public bool SilentUpdates { get; set; }
    public bool SilentInstalls { get; set; } = true;
    public bool CheckUpdatesOnStartup { get; set; }
    public bool IncludeUnknown { get; set; } = true;
    public bool IncludePinned { get; set; } = true;
    public bool EnableNotifications { get; set; } = true;
}
