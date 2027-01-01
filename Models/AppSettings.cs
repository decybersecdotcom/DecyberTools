namespace DecyberTools.Models;

public sealed class AppSettings
{
    /// <summary>System, Light o Dark.</summary>
    public string Theme { get; set; } = "System";
    /// <summary>Buscar y descargar versiones nuevas de Decyber Tools al abrirlo.</summary>
    public bool UpdateApp { get; set; } = true;
    public bool SilentUpdates { get; set; }
    public bool SilentInstalls { get; set; } = true;
    public bool CheckUpdatesOnStartup { get; set; }
    public bool IncludeUnknown { get; set; } = true;
    public bool IncludePinned { get; set; } = true;
    public bool EnableNotifications { get; set; } = true;
}
