namespace DecyberTools.Services;

/// <summary>
/// Aplicaciones que vienen con Windows o que instala el fabricante. La clasificación parte de Win11Debloat (MIT), más prudente:
/// lo que puede guardar datos o usarse a diario es Opcional. Nunca se marcan solas.
/// </summary>
public static class WindowsApps
{
    public const string Expendable = "Prescindible", Optional = "Opcional", Essential = "Necesaria";

    private static readonly Dictionary<string, (string Level, string Note)> Known = Build();

    /// <summary>Nivel y para qué sirve, o null si no es una aplicación de Windows conocida.</summary>
    public static (string Level, string Note)? Describe(string id)
    {
        if (!id.StartsWith(@"MSIX\", StringComparison.OrdinalIgnoreCase)) return null;
        var name = id[5..].Split('_')[0];
        if (Known.TryGetValue(name, out var known)) return known;
        return Components.Any(c => name.StartsWith(c, StringComparison.OrdinalIgnoreCase)) ? (Essential, "Componente que usan otras aplicaciones") : null;
    }

    public static bool IsEssential(string id) => Describe(id)?.Level == Essential;

    // Bibliotecas, idiomas y formatos de imagen o vídeo.
    private static readonly string[] Components = ["Microsoft.VCLibs", "Microsoft.NET.Native", "Microsoft.UI.Xaml", "Microsoft.WindowsAppRuntime", "MicrosoftCorporationII.WinAppRuntime", "Microsoft.WinAppRuntime",
        "Microsoft.Services.Store", "Microsoft.LanguageExperiencePack", "Microsoft.Ink.Handwriting", "Microsoft.DirectXRuntime", "Microsoft.HEIFImage", "Microsoft.HEVCVideo", "Microsoft.VP9Video", "Microsoft.AV1Video",
        "Microsoft.AVCEncoder", "Microsoft.MPEG2Video", "Microsoft.WebMedia", "Microsoft.WebpImage", "Microsoft.RawImage"];

    private static Dictionary<string, (string, string)> Build()
    {
        var map = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        void Add(string level, (string Name, string Note)[] apps) { foreach (var (name, note) in apps) map[name] = (level, note); }
        Add(Expendable, ExpendableApps); Add(Optional, OptionalApps); Add(Essential, EssentialApps);
        return map;
    }

    private static (string, string)[] ExpendableApps =>
    [
        ("Clipchamp.Clipchamp", "Editor de vídeo de Microsoft"),
        ("Microsoft.BingNews", "Noticias de MSN"),
        ("Microsoft.BingWeather", "El tiempo de MSN"),
        ("Microsoft.BingFinance", "Finanzas de MSN"),
        ("Microsoft.BingSports", "Deportes de MSN"),
        ("Microsoft.BingSearch", "Búsqueda de Bing en Windows"),
        ("Microsoft.Copilot", "Asistente de IA de Microsoft"),
        ("Microsoft.Windows.AIHub", "Centro de IA"),
        ("Microsoft.549981C3F5F10", "Cortana, ya retirada"),
        ("Microsoft.Getstarted", "Consejos para empezar"),
        ("Microsoft.Microsoft3DViewer", "Visor 3D, ya retirado"),
        ("Microsoft.3DBuilder", "Diseño 3D, ya retirado"),
        ("Microsoft.Print3D", "Impresión 3D, ya retirada"),
        ("Microsoft.MixedReality.Portal", "Realidad mixta, ya retirada"),
        ("Microsoft.MicrosoftOfficeHub", "Acceso a Microsoft 365; no es Office"),
        ("Microsoft.MicrosoftSolitaireCollection", "Juegos de cartas con anuncios"),
        ("Microsoft.Office.Sway", "Presentaciones web"),
        ("Microsoft.OneConnect", "Planes de datos móviles"),
        ("Microsoft.SkypeApp", "Skype, ya retirado"),
        ("Microsoft.Windows.DevHome", "Panel para programadores, ya retirado"),
        ("Microsoft.WindowsFeedbackHub", "Enviar comentarios a Microsoft"),
        ("Microsoft.WindowsMaps", "Mapas, ya retirado"),
        ("Microsoft.ZuneVideo", "Películas y TV"),
        ("Microsoft.People", "Contactos, ya retirada"),
        ("Microsoft.windowscommunicationsapps", "Correo y Calendario antiguos, ya retirados"),
        ("Microsoft.Messaging", "Mensajes, ya retirada"),
        ("Microsoft.Wallet", "Cartera, ya retirada"),
        ("Microsoft.PCManager", "Limpieza y optimización"),
        ("Microsoft.MicrosoftPCManager", "Limpieza y optimización"),
        ("king.com.CandyCrushSaga", "Juego promocionado"),
        ("king.com.CandyCrushSodaSaga", "Juego promocionado"),
        ("king.com.BubbleWitch3Saga", "Juego promocionado"),
        ("Disney.37853FC22B2CE", "Disney+ promocionada"),
        ("BytedancePte.Ltd.TikTok", "TikTok promocionada"),
        ("FACEBOOK.FACEBOOK", "Facebook promocionada"),
        ("Facebook.Instagram", "Instagram promocionada"),
        ("AmazonVideo.PrimeVideo", "Prime Video promocionada"),
        ("7EE7776C.LinkedInforWindows", "LinkedIn promocionada"),
    ];

    private static (string, string)[] OptionalApps =>
    [
        ("Microsoft.MicrosoftStickyNotes", "Guarda antes lo que tengas escrito"),
        ("Microsoft.Todos", "Listas de tareas"),
        ("Microsoft.WindowsAlarms", "Alarmas, temporizador y cronómetro"),
        ("Microsoft.WindowsSoundRecorder", "Notas de voz"),
        ("Microsoft.PowerAutomateDesktop", "Automatizar tareas"),
        ("Microsoft.Office.OneNote", "OneNote antiguo"),
        ("Microsoft.Whiteboard", "Dibujo compartido"),
        ("Microsoft.OutlookForWindows", "Outlook nuevo: correo y calendario"),
        ("Microsoft.Paint", "Dibujo y edición sencilla"),
        ("Microsoft.MSPaint", "Paint 3D"),
        ("Microsoft.Windows.Photos", "Ver y retocar fotos"),
        ("Microsoft.OneDrive.Photos", "Fotos de OneDrive"),
        ("Microsoft.OneDriveSync", "Archivos en la nube: comprueba antes que están en tu equipo"),
        ("Microsoft.WindowsCalculator", "Cuentas y conversión de unidades"),
        ("Microsoft.WindowsCamera", "Fotos y vídeo con la cámara del equipo"),
        ("Microsoft.WindowsNotepad", "Editor de texto sencillo"),
        ("Microsoft.ScreenSketch", "Capturas de pantalla (Win+Mayús+S)"),
        ("Microsoft.WindowsTerminal", "Consola de Windows"),
        ("Microsoft.YourPhone", "Enlace Móvil: conecta el teléfono"),
        ("MicrosoftWindows.CrossDevice", "Uso conjunto con el teléfono"),
        ("MicrosoftWindows.Client.WebExperience", "Widgets"),
        ("Microsoft.WidgetsPlatformRuntime", "Base de los widgets"),
        ("Microsoft.StartExperiencesApp", "Noticias de los widgets"),
        ("Microsoft.ZuneMusic", "Música y vídeo"),
        ("Microsoft.GamingApp", "Aplicación Xbox: juegos de Game Pass"),
        ("Microsoft.XboxApp", "Compañero de la consola Xbox"),
        ("Microsoft.XboxGamingOverlay", "Game Bar (Win+G)"),
        ("Microsoft.XboxGameOverlay", "Complemento de Game Bar"),
        ("Microsoft.M365Companions", "Accesos de Microsoft 365"),
        ("Microsoft.RemoteDesktop", "Conectarse a otros equipos"),
        ("MicrosoftCorporationII.QuickAssist", "Ayuda a distancia"),
        ("MicrosoftCorporationII.MicrosoftFamily", "Control parental"),
        ("MicrosoftTeams", "Reuniones y chat, versión personal"),
        ("MSTeams", "Reuniones y chat"),
        ("5319275A.WhatsAppDesktop", "Mensajería"),
        ("SpotifyAB.SpotifyMusic", "Música"),
    ];

    private static (string, string)[] EssentialApps =>
    [
        ("Microsoft.WindowsStore", "Tienda: sin ella no se recuperan las demás"),
        ("Microsoft.StorePurchaseApp", "Compras y licencias de la Store"),
        ("Microsoft.DesktopAppInstaller", "WinGet: lo usa esta aplicación"),
        ("Microsoft.Winget.Source", "Catálogo de WinGet"),
        ("Microsoft.SecHealthUI", "Antivirus y cortafuegos de Windows"),
        ("Microsoft.MicrosoftEdge.Stable", "Edge: lo usan otras partes de Windows"),
        ("Microsoft.GetHelp", "Solucionadores de problemas de Windows"),
        ("Microsoft.ApplicationCompatibilityEnhancements", "Compatibilidad de programas"),
        ("Microsoft.XboxIdentityProvider", "Inicio de sesión de los juegos"),
        ("Microsoft.Xbox.TCUI", "Ventanas de Xbox dentro de los juegos"),
    ];
}
