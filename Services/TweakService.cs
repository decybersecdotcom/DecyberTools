using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using DecyberTools.Models;

namespace DecyberTools.Services;

public sealed class TweakService
{
    private readonly string _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DecyberTools");
    private string BackupPath => Path.Combine(_folder, "tweaks-backup.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private sealed record RegAction(string Hive, string Path, string Name, int Value, string? Text = null)
    {
        public object Expected => Text is null ? Value : Text;
    }
    private sealed record Def(string Id, string Category, string Name, string Description, string Risk, string Scope, bool Admin, bool Restart, RegAction[] Actions);

    private readonly List<Def> _defs =
    [
        new("privacy-diagnostics", "Privacidad", "Reducir datos de diagnóstico", "Limita los datos de diagnóstico a los requeridos por Windows.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1)]),
        new("privacy-tailored", "Privacidad", "Desactivar experiencias personalizadas", "Evita recomendaciones basadas en datos de diagnóstico.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)]),
        new("privacy-adid", "Privacidad", "Desactivar ID de publicidad", "Impide que las aplicaciones utilicen el identificador publicitario de Windows.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0)]),
        new("privacy-activity", "Privacidad", "Desactivar historial de actividad", "Evita publicar y cargar la actividad del usuario.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0)]),
        new("privacy-apptrack", "Privacidad", "Desactivar seguimiento de inicio de apps", "Reduce el seguimiento usado para personalizar Inicio y Búsqueda.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0)]),
        new("privacy-speech", "Privacidad", "Desactivar reconocimiento de voz online", "Desactiva el consentimiento para el reconocimiento de voz en la nube.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0)]),
        new("privacy-input", "Privacidad", "Desactivar personalización de escritura", "Reduce la personalización de entrada y escritura.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", 0)]),
        new("privacy-oobe", "Privacidad", "Ocultar experiencia de privacidad al iniciar sesión", "Evita que Windows vuelva a mostrar la experiencia de privacidad de OOBE.", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\OOBE", "DisablePrivacyExperience", 1)]),

        new("ads-silent", "Anuncios y sugerencias", "Bloquear instalaciones promocionadas", "Evita instalaciones silenciosas de aplicaciones sugeridas.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0)]),
        new("ads-general", "Anuncios y sugerencias", "Desactivar consejos y sugerencias", "Reduce consejos, sugerencias y contenido promocional de Windows.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0)]),
        new("ads-welcome", "Anuncios y sugerencias", "Desactivar experiencia de bienvenida", "Desactiva recomendaciones después de actualizaciones e inicios de sesión.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0)]),
        new("ads-settings", "Anuncios y sugerencias", "Desactivar sugerencias en Configuración", "Reduce contenido sugerido dentro de la aplicación Configuración.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0), A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0), A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0)]),
        new("ads-start", "Anuncios y sugerencias", "Desactivar recomendaciones de Inicio", "Reduce promociones y recomendaciones del menú Inicio.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 0)]),
        new("ads-spotlight", "Anuncios y sugerencias", "Desactivar Spotlight en pantalla de bloqueo", "Desactiva el contenido rotativo de Windows Spotlight.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenEnabled", 0)]),

        new("search-bing", "Explorador e interfaz", "Desactivar resultados web de Bing", "Evita resultados web integrados en la búsqueda de Windows.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0)]),
        new("explorer-extensions", "Explorador e interfaz", "Mostrar extensiones de archivo", "Muestra siempre extensiones como .exe, .pdf y .txt en el Explorador.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0)]),
        new("explorer-hidden", "Explorador e interfaz", "Mostrar archivos ocultos", "Muestra archivos y carpetas ocultos en el Explorador.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 1)]),
        new("explorer-thispc", "Explorador e interfaz", "Abrir Explorador en Este equipo", "Hace que el Explorador abra Este equipo en lugar de Inicio.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1)]),
        new("ui-darkapps", "Explorador e interfaz", "Modo oscuro para aplicaciones", "Activa el tema oscuro de las aplicaciones compatibles.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0)]),
        new("ui-darksystem", "Explorador e interfaz", "Modo oscuro del sistema", "Activa el tema oscuro de Inicio, barra de tareas y superficies del sistema.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0)]),
        new("ui-transparency", "Explorador e interfaz", "Desactivar transparencias", "Reduce transparencias para una interfaz más simple y ligera.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)]),

        new("taskbar-widgets", "Barra de tareas", "Ocultar Widgets", "Oculta el botón Widgets de la barra de tareas.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0)]),
        new("taskbar-search", "Barra de tareas", "Ocultar cuadro de búsqueda", "Oculta el cuadro/icono de búsqueda de la barra de tareas.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0)]),
        new("taskbar-taskview", "Barra de tareas", "Ocultar Vista de tareas", "Oculta el botón Vista de tareas.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0)]),
        new("taskbar-endtask", "Barra de tareas", "Activar Finalizar tarea", "Añade Finalizar tarea al menú contextual de aplicaciones de la barra de tareas.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1)]),

        new("gaming-dvr", "Gaming", "Desactivar Game DVR", "Desactiva la captura en segundo plano de Game DVR.", "Recomendado", "Usuario", false, false, [A("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0), A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)]),
        new("gaming-gamemode", "Gaming", "Activar Game Mode", "Mantiene activado el modo Juego de Windows.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1)]),
        new("performance-throttle", "Rendimiento", "Desactivar Power Throttling", "Evita que Windows limite procesos en segundo plano para ahorrar energía. Recomendado solo en sobremesa/rendimiento.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1)]),
        new("performance-visual", "Rendimiento", "Priorizar rendimiento visual", "Reduce efectos visuales y animaciones de Windows.", "Avanzado", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2)]),

        new("ai-copilot", "IA / Copilot / Recall", "Desactivar Windows Copilot (legacy)", "Política antigua TurnOffWindowsCopilot. Microsoft la marca como obsoleta y no controla la nueva experiencia de Copilot.", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)]),
        new("ai-recall", "IA / Copilot / Recall", "Desactivar Recall", "Impide habilitar Recall mediante política en sistemas compatibles.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0)]),
        new("ai-clicktodo", "IA / Copilot / Recall", "Desactivar Click to Do", "Desactiva Click to Do en equipos Copilot+ compatibles.", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\Shell\ClickToDo", "DisableClickToDo", 1)]),
        new("telemetry-ceip", "Telemetría", "Desactivar CEIP", "Desactiva la participación en el programa de mejora de la experiencia de usuario.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0)]),
        new("telemetry-feedback", "Telemetría", "Reducir solicitudes de comentarios", "Reduce la frecuencia de solicitudes de comentarios de Windows.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0)]),
        new("telemetry-appcompat", "Telemetría", "Reducir telemetría de compatibilidad", "Desactiva la recopilación de datos de compatibilidad cuando la política está disponible.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0)]),
        new("telemetry-inventory", "Telemetría", "Desactivar inventario de aplicaciones", "Impide que el inventario de aplicaciones envíe datos mediante la política de compatibilidad.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1)]),
        new("telemetry-steps", "Telemetría", "Desactivar Steps Recorder", "Deshabilita el Grabador de pasos mediante directiva.", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableUAR", 1)]),
        new("telemetry-handwriting", "Telemetría", "Desactivar recopilación de escritura", "Reduce la recopilación de datos de escritura y entrada manuscrita.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\TabletPC", "PreventHandwritingDataSharing", 1)]),
        new("telemetry-inputdata", "Telemetría", "Desactivar recopilación de datos de entrada", "Impide que Windows recopile datos adicionales de entrada para personalización.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1), A("HKLM", @"SOFTWARE\Policies\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1)]),
        new("telemetry-settingssync", "Telemetría", "Desactivar sincronización de ajustes", "Evita que Windows sincronice determinadas preferencias con la cuenta Microsoft.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\SettingSync", "DisableSettingSync", 2), A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\SettingSync", "DisableSettingSyncUserOverride", 1)]),
        new("privacy-location", "Privacidad", "Desactivar ubicación de Windows", "Desactiva la plataforma de ubicación mediante política de equipo.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation", 1)]),
        new("privacy-sensors", "Privacidad", "Desactivar sensores", "Desactiva el acceso general a sensores mediante política.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableSensors", 1)]),
        new("privacy-finddevice", "Privacidad", "Desactivar Buscar mi dispositivo", "Desactiva la función Buscar mi dispositivo mediante directiva.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\FindMyDevice", "AllowFindMyDevice", 0)]),
        new("privacy-clipboardcloud", "Privacidad", "Desactivar portapapeles en la nube", "Evita la sincronización del historial del portapapeles entre dispositivos.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0)]),
        new("privacy-clipboardhistory", "Privacidad", "Desactivar historial del portapapeles", "Desactiva el historial del portapapeles a nivel de equipo.", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory", 0)]),
        new("privacy-accountinfo", "Privacidad", "Restringir información de cuenta", "Reduce el acceso de aplicaciones a información de la cuenta mediante política.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessAccountInfo", 2)]),
        new("privacy-callhistory", "Privacidad", "Restringir historial de llamadas", "Reduce el acceso de aplicaciones al historial de llamadas.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCallHistory", 2)]),
        new("privacy-messaging", "Privacidad", "Restringir mensajería de aplicaciones", "Reduce el acceso de aplicaciones a funciones de mensajería.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMessaging", 2)]),
        new("ads-lockscreen", "Anuncios y sugerencias", "Desactivar sugerencias en pantalla de bloqueo", "Reduce contenido sugerido y promociones en la pantalla de bloqueo.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0)]),
        new("ads-preinstalled", "Anuncios y sugerencias", "Desactivar apps preinstaladas sugeridas", "Reduce recomendaciones y provisionado promocional para el usuario.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0)]),
        new("ads-preinstalled-ever", "Anuncios y sugerencias", "Desactivar apps sugeridas históricas", "Marca desactivada la experiencia de apps preinstaladas sugeridas.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEverEnabled", 0)]),
        new("ads-softlanding", "Anuncios y sugerencias", "Desactivar recomendaciones SoftLanding", "Reduce mensajes de introducción y recomendaciones promocionales.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0)]),
        new("ads-scoobe", "Anuncios y sugerencias", "Desactivar configuración posterior al inicio", "Evita que Windows muestre sugerencias para terminar de configurar el dispositivo.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)]),
        new("explorer-fullpath", "Explorador e interfaz", "Mostrar ruta completa en título", "Muestra la ruta completa de la carpeta en la barra de título del Explorador.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState", "FullPath", 1)]),
        new("explorer-checkboxes", "Explorador e interfaz", "Mostrar casillas de selección", "Muestra casillas de selección de elementos en el Explorador.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "AutoCheckSelect", 1)]),
        new("explorer-compressedcolor", "Explorador e interfaz", "Colorear archivos comprimidos/cifrados", "Muestra archivos NTFS comprimidos o cifrados con color.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowEncryptCompressedColor", 1)]),
        new("explorer-syncprovider", "Explorador e interfaz", "Ocultar avisos de proveedor de sincronización", "Reduce mensajes promocionales del Explorador relacionados con servicios en la nube.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0)]),
        new("explorer-separateprocess", "Explorador e interfaz", "Abrir ventanas del Explorador en proceso separado", "Aísla ventanas del Explorador para mejorar estabilidad a costa de algo de memoria.", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess", 1)]),
        new("ui-animations", "Explorador e interfaz", "Reducir animaciones de Windows", "Desactiva animaciones de minimizar y maximizar ventanas.", "Opcional", "Usuario", false, false, [T("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0")]),
        new("start-recent", "Inicio", "Ocultar elementos recientes en Inicio", "Evita mostrar elementos abiertos recientemente en Inicio, listas de accesos directos y Explorador.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", 0)]),
        new("start-morepins", "Inicio", "Mostrar más elementos anclados", "Configura Inicio para priorizar elementos anclados cuando la versión lo admite.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_Layout", 1)]),
        new("start-accountnotifications", "Inicio", "Desactivar notificaciones de cuenta en Inicio", "Reduce avisos y promociones de cuenta dentro del menú Inicio.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_AccountNotifications", 0)]),
        new("start-recommendations", "Inicio", "Reducir recomendaciones de Inicio", "Desactiva contenido recomendado adicional cuando la versión de Windows lo permite.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 0)]),
        new("start-frequent", "Inicio", "Ocultar aplicaciones más usadas", "Impide mostrar la lista de aplicaciones más usadas en Inicio.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0)]),
        new("start-notifications", "Inicio", "Desactivar recomendaciones de notificaciones de Inicio", "Reduce notificaciones de recomendaciones del menú Inicio.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_NotifyNewApps", 0)]),
        new("taskbar-chat", "Barra de tareas", "Ocultar Chat/Teams", "Oculta el botón Chat de la barra de tareas cuando está presente.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0)]),
        new("taskbar-copilot", "Barra de tareas", "Ocultar botón Copilot", "Oculta el botón de Copilot en la barra de tareas cuando existe.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0)]),
        new("taskbar-left", "Barra de tareas", "Alinear barra de tareas a la izquierda", "Coloca los iconos principales de la barra de tareas a la izquierda.", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 0)]),
        new("taskbar-badges", "Barra de tareas", "Ocultar distintivos de aplicaciones", "Oculta distintivos/contadores en botones de la barra de tareas.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarBadges", 0)]),
        new("edge-personalization", "Edge", "Desactivar personalización y anuncios de Edge", "Desactiva la política de personalización, publicidad y recomendaciones de Edge.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "PersonalizationReportingEnabled", 0)]),
        new("edge-shopping", "Edge", "Desactivar compras en Edge", "Desactiva las funciones de compras y comparación de precios de Edge.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "EdgeShoppingAssistantEnabled", 0)]),
        new("edge-sidebar", "Edge", "Desactivar barra lateral de Edge", "Desactiva la barra lateral/HubsSidebar de Microsoft Edge.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0)]),
        new("edge-startupboost", "Edge", "Desactivar Startup Boost", "Evita que Edge mantenga procesos precargados para acelerar el inicio.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0)]),
        new("edge-background", "Edge", "Desactivar Edge en segundo plano", "Evita que extensiones y aplicaciones de Edge sigan ejecutándose al cerrar el navegador.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0)]),
        new("edge-prelaunch", "Edge", "Evitar precarga de Edge", "Reduce la precarga automática de Microsoft Edge por políticas del sistema.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\MicrosoftEdge\Main", "AllowPrelaunch", 0)]),
        new("gaming-gamebar", "Gaming", "Desactivar Xbox Game Bar", "Desactiva la apertura automática de Xbox Game Bar.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\GameBar", "ShowStartupPanel", 0)]),
        new("gaming-nag", "Gaming", "Desactivar sugerencias de Game Bar", "Reduce avisos de Game Bar al iniciar juegos.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\GameBar", "ShowGameModeNotifications", 0)]),
        new("gaming-captureaudio", "Gaming", "Desactivar captura de audio", "Evita la captura de audio en segundo plano por Game DVR.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AudioCaptureEnabled", 0)]),
        new("performance-startupdelay", "Rendimiento", "Reducir retardo de aplicaciones al inicio", "Elimina el retardo artificial usado al lanzar ciertas aplicaciones después del inicio de sesión.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0)]),
        new("performance-backgroundapps", "Rendimiento", "Reducir aplicaciones en segundo plano", "Configura la política global para restringir ejecución en segundo plano de apps modernas.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2)]),
        new("performance-fso", "Rendimiento", "Desactivar optimizaciones de pantalla completa", "Activa la preferencia de deshabilitar optimizaciones de pantalla completa para el usuario.", "Avanzado", "Usuario", false, true, [A("HKCU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2)]),
        new("performance-hwsch", "Rendimiento", "Activar programación GPU por hardware", "Solicita programación de GPU acelerada por hardware cuando el controlador y GPU lo soportan.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)]),
        new("wu-driver", "Windows Update", "No incluir controladores con Windows Update", "Evita que Windows Update incluya controladores en actualizaciones de calidad.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1)]),
        new("wu-restart", "Windows Update", "Evitar reinicio automático con usuario conectado", "Evita reinicios automáticos programados mientras haya usuarios conectados.", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1)]),
        new("wu-notify", "Windows Update", "Notificar antes de descargar", "Configura el comportamiento de actualización automática para notificar antes de descargar.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 2)]),
        new("wu-featuretarget", "Windows Update", "Desactivar ofertas de versión preliminar", "Evita activar determinadas experiencias previas controladas por políticas.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ManagePreviewBuilds", 1)]),
        new("network-llmnr", "Red", "Desactivar LLMNR", "Desactiva resolución multicast LLMNR para reducir exposición en redes locales.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0)]),
        new("network-nla", "Red", "Desactivar sondeo web de conectividad", "Desactiva el sondeo activo NCSI; puede afectar el icono de estado de Internet.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Services\NlaSvc\Parameters\Internet", "EnableActiveProbing", 0)]),
        new("network-deliveryopt", "Red", "Limitar Delivery Optimization a red local", "Evita compartir descargas de Windows Update con equipos de Internet.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 1)]),
        new("ai-windowsai", "IA / Copilot / Recall", "Desactivar experiencias de IA de Windows", "Aplica una política restrictiva para determinadas experiencias de Windows AI cuando está soportada.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1)]),
        new("ai-copilot-user", "IA / Copilot / Recall", "Ocultar Copilot para el usuario", "Refuerza la política de desactivación de Copilot en el perfil actual.", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1)]),
        new("ai-websearch", "IA / Copilot / Recall", "Desactivar búsqueda web en Windows Search", "Aplica política para evitar integración web en la búsqueda cuando Windows la respeta.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1)]),
        new("perm-camera", "Permisos", "Restringir cámara para aplicaciones", "Configura la directiva global de aplicaciones para denegar acceso a la cámara.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCamera", 2)]),
        new("perm-microphone", "Permisos", "Restringir micrófono para aplicaciones", "Configura la directiva global de aplicaciones para denegar acceso al micrófono.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMicrophone", 2)]),
        new("perm-notifications", "Permisos", "Restringir notificaciones de aplicaciones", "Configura la directiva global de privacidad para notificaciones de aplicaciones.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessNotifications", 2)]),
        new("perm-calendar", "Permisos", "Restringir calendario para aplicaciones", "Configura la directiva global de privacidad para acceso al calendario.", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCalendar", 2)]),
        new("system-longpaths", "Sistema", "Activar rutas largas Win32", "Permite rutas Win32 de más de 260 caracteres para aplicaciones compatibles.", "Recomendado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1)]),
        new("system-verbose", "Sistema", "Mostrar mensajes detallados de inicio/cierre", "Muestra información detallada durante inicio, cierre de sesión y apagado.", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1)]),
        new("system-autoplay", "Sistema", "Desactivar AutoPlay", "Desactiva AutoPlay para reducir ejecuciones automáticas al conectar medios.", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", 1)]),
        new("system-aero-shake", "Sistema", "Desactivar Aero Shake", "Evita minimizar otras ventanas al agitar una ventana.", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking", 1)]),
        new("edge3-signin", "Edge", "Desactivar inicio de sesión del navegador", "Desactivar inicio de sesión del navegador", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BrowserSignin", 0)]),
        new("edge3-top-sites", "Edge", "Ocultar sitios patrocinados en nueva pestaña", "Ocultar sitios patrocinados en nueva pestaña", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "NewTabPageHideDefaultTopSites", 1)]),
        new("edge3-default-browser", "Edge", "Evitar aviso para establecer Edge predeterminado", "Evitar aviso para establecer Edge predeterminado", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "DefaultBrowserSettingEnabled", 0)]),
        new("edge3-collections", "Edge", "Desactivar Colecciones", "Desactivar Colecciones", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "EdgeCollectionsEnabled", 0)]),
        new("edge3-shopping-v3", "Edge", "Desactivar compras de Edge", "Desactivar compras de Edge", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "EdgeShoppingAssistantEnabled", 0)]),
        new("edge3-firstrun-v3", "Edge", "Ocultar primer inicio de Edge", "Ocultar primer inicio de Edge", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "HideFirstRunExperience", 1)]),
        new("edge3-gamer-v3", "Edge", "Desactivar Gamer Mode de Edge", "Desactivar Gamer Mode de Edge", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "GamerModeEnabled", 0)]),
        new("edge3-sidebar-v3", "Edge", "Desactivar barra lateral de Edge", "Desactivar barra lateral de Edge", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0)]),
        new("edge3-import-v3", "Edge", "Desactivar importación en cada inicio", "Desactivar importación en cada inicio", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "ImportOnEachLaunch", 0)]),
        new("edge3-boost-v3", "Edge", "Desactivar Startup Boost", "Desactivar Startup Boost", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0)]),
        new("edge3-quicklinks-v3", "Edge", "Ocultar Quick Links", "Ocultar Quick Links", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "NewTabPageQuickLinksEnabled", 0)]),
        new("edge3-feedback-v3", "Edge", "Desactivar comentarios de usuario", "Desactivar comentarios de usuario", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "UserFeedbackAllowed", 0)]),
        new("edge3-background-v3", "Edge", "Desactivar modo en segundo plano", "Desactivar modo en segundo plano", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0)]),
        new("edge3-password-v3", "Edge", "Desactivar gestor de contraseñas", "Desactivar gestor de contraseñas", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "PasswordManagerEnabled", 0)]),
        new("edge3-autofill-address", "Edge", "Desactivar autocompletado de direcciones", "Desactivar autocompletado de direcciones", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "AutofillAddressEnabled", 0)]),
        new("edge3-autofill-credit", "Edge", "Desactivar autocompletado de tarjetas", "Desactivar autocompletado de tarjetas", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "AutofillCreditCardEnabled", 0)]),
        new("edge3-translate", "Edge", "Desactivar oferta de traducción", "Desactivar oferta de traducción", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "TranslateEnabled", 0)]),
        new("edge3-smartscreen-pua", "Edge", "Activar bloqueo PUA de SmartScreen", "Activar bloqueo PUA de SmartScreen", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "SmartScreenPuaEnabled", 1)]),
        new("edge3-typosquatting", "Edge", "Activar comprobación de typosquatting", "Activar comprobación de typosquatting", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "TyposquattingCheckerEnabled", 1)]),
        new("edge3-tracking", "Edge", "Activar prevención de seguimiento", "Activar prevención de seguimiento", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "TrackingPrevention", 3)]),
        new("edge3-personalization", "Edge", "Desactivar personalización de anuncios y búsquedas", "Desactivar personalización de anuncios y búsquedas", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "PersonalizationReportingEnabled", 0)]),
        new("edge3-metrics", "Edge", "Desactivar informes de métricas", "Desactivar informes de métricas", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "MetricsReportingEnabled", 0)]),
        new("edge3-alternate-error", "Edge", "Desactivar páginas de error alternativas", "Desactivar páginas de error alternativas", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "AlternateErrorPagesEnabled", 0)]),
        new("edge3-search-suggest", "Edge", "Desactivar sugerencias de búsqueda", "Desactivar sugerencias de búsqueda", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "SearchSuggestEnabled", 0)]),
        new("edge3-startup-dialog", "Edge", "Ocultar diálogo de inicio predeterminado", "Ocultar diálogo de inicio predeterminado", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "DefaultBrowserSettingsCampaignEnabled", 0)]),
        new("perm3-location", "Permisos", "Restringir ubicación para aplicaciones", "Restringir ubicación para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessLocation", 2)]),
        new("perm3-camera", "Permisos", "Restringir cámara para aplicaciones", "Restringir cámara para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCamera", 2)]),
        new("perm3-microphone", "Permisos", "Restringir micrófono para aplicaciones", "Restringir micrófono para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMicrophone", 2)]),
        new("perm3-notifications", "Permisos", "Restringir notificaciones para aplicaciones", "Restringir notificaciones para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessNotifications", 2)]),
        new("perm3-account", "Permisos", "Restringir información de cuenta para aplicaciones", "Restringir información de cuenta para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessAccountInfo", 2)]),
        new("perm3-contacts", "Permisos", "Restringir contactos para aplicaciones", "Restringir contactos para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessContacts", 2)]),
        new("perm3-calendar", "Permisos", "Restringir calendario para aplicaciones", "Restringir calendario para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCalendar", 2)]),
        new("perm3-callhistory", "Permisos", "Restringir historial de llamadas para aplicaciones", "Restringir historial de llamadas para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCallHistory", 2)]),
        new("perm3-email", "Permisos", "Restringir correo para aplicaciones", "Restringir correo para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessEmail", 2)]),
        new("perm3-tasks", "Permisos", "Restringir tareas para aplicaciones", "Restringir tareas para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessTasks", 2)]),
        new("perm3-messaging", "Permisos", "Restringir mensajería para aplicaciones", "Restringir mensajería para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMessaging", 2)]),
        new("perm3-radios", "Permisos", "Restringir radios para aplicaciones", "Restringir radios para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessRadios", 2)]),
        new("perm3-devices", "Permisos", "Restringir dispositivos no emparejados para aplicaciones", "Restringir dispositivos no emparejados para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessTrustedDevices", 2)]),
        new("perm3-diagnostics", "Permisos", "Restringir diagnóstico de otras aplicaciones para aplicaciones", "Restringir diagnóstico de otras aplicaciones para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsGetDiagnosticInfo", 2)]),
        new("perm3-background", "Permisos", "Restringir ejecución en segundo plano para aplicaciones", "Restringir ejecución en segundo plano para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2)]),
        new("perm3-motion", "Permisos", "Restringir movimiento para aplicaciones", "Restringir movimiento para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMotion", 2)]),
        new("perm3-voice", "Permisos", "Restringir activación por voz para aplicaciones", "Restringir activación por voz para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsActivateWithVoice", 2)]),
        new("perm3-voice-lock", "Permisos", "Restringir activación por voz en bloqueo para aplicaciones", "Restringir activación por voz en bloqueo para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsActivateWithVoiceAboveLock", 2)]),
        new("perm3-graphics", "Permisos", "Restringir captura gráfica para aplicaciones", "Restringir captura gráfica para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessGraphicsCaptureProgrammatic", 2)]),
        new("perm3-graphics-border", "Permisos", "Restringir captura gráfica sin borde para aplicaciones", "Restringir captura gráfica sin borde para aplicaciones", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessGraphicsCaptureWithoutBorder", 2)]),
        new("ads3-content338387", "Anuncios y sugerencias", "Desactivar contenido de bloqueo 338387", "Desactivar contenido de bloqueo 338387", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", 0)]),
        new("ads3-content338388", "Anuncios y sugerencias", "Desactivar contenido sugerido 338388", "Desactivar contenido sugerido 338388", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled", 0)]),
        new("ads3-content338389", "Anuncios y sugerencias", "Desactivar consejos generales", "Desactivar consejos generales", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0)]),
        new("ads3-content310093", "Anuncios y sugerencias", "Desactivar experiencia de bienvenida", "Desactivar experiencia de bienvenida", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0)]),
        new("ads3-content338393", "Anuncios y sugerencias", "Desactivar sugerencias de Configuración", "Desactivar sugerencias de Configuración", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0)]),
        new("ads3-content353694", "Anuncios y sugerencias", "Desactivar sugerencias 353694", "Desactivar sugerencias 353694", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0)]),
        new("ads3-content353696", "Anuncios y sugerencias", "Desactivar sugerencias 353696", "Desactivar sugerencias 353696", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0)]),
        new("ads3-silentapps", "Anuncios y sugerencias", "Bloquear instalaciones silenciosas", "Bloquear instalaciones silenciosas", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0)]),
        new("ads3-preinstalled", "Anuncios y sugerencias", "Bloquear apps preinstaladas sugeridas", "Bloquear apps preinstaladas sugeridas", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0)]),
        new("ads3-preinstalledever", "Anuncios y sugerencias", "Bloquear historial de apps sugeridas", "Bloquear historial de apps sugeridas", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEverEnabled", 0)]),
        new("ads3-oemapps", "Anuncios y sugerencias", "Bloquear apps OEM sugeridas", "Bloquear apps OEM sugeridas", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0)]),
        new("ads3-softlanding", "Anuncios y sugerencias", "Desactivar Soft Landing", "Desactivar Soft Landing", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0)]),
        new("ads3-systempane", "Anuncios y sugerencias", "Desactivar sugerencias del panel del sistema", "Desactivar sugerencias del panel del sistema", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0)]),
        new("ads3-rotating", "Anuncios y sugerencias", "Desactivar Spotlight rotativo", "Desactivar Spotlight rotativo", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenEnabled", 0)]),
        new("ads3-overlay", "Anuncios y sugerencias", "Desactivar overlays de Spotlight", "Desactivar overlays de Spotlight", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0)]),
        new("ads3-slideshow", "Anuncios y sugerencias", "Desactivar slideshow de bloqueo", "Desactivar slideshow de bloqueo", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SlideshowEnabled", 0)]),
        new("ui3-fileext", "Explorador e interfaz", "Mostrar extensiones", "Mostrar extensiones", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0)]),
        new("ui3-hidden", "Explorador e interfaz", "Mostrar archivos ocultos", "Mostrar archivos ocultos", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 1)]),
        new("ui3-superhidden", "Explorador e interfaz", "Mostrar archivos protegidos", "Mostrar archivos protegidos", "Avanzado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSuperHidden", 1)]),
        new("ui3-compact", "Explorador e interfaz", "Activar vista compacta", "Activar vista compacta", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 1)]),
        new("ui3-checkbox", "Explorador e interfaz", "Mostrar casillas de selección", "Mostrar casillas de selección", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "AutoCheckSelect", 1)]),
        new("ui3-statusbar", "Explorador e interfaz", "Mostrar barra de estado", "Mostrar barra de estado", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowStatusBar", 1)]),
        new("ui3-separate", "Explorador e interfaz", "Procesos separados para carpetas", "Procesos separados para carpetas", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess", 1)]),
        new("ui3-snapflyout", "Explorador e interfaz", "Desactivar flyout Snap", "Desactivar flyout Snap", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout", 0)]),
        new("ui3-taskview", "Explorador e interfaz", "Ocultar Vista de tareas", "Ocultar Vista de tareas", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0)]),
        new("ui3-widgets", "Explorador e interfaz", "Ocultar Widgets", "Ocultar Widgets", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0)]),
        new("ui3-chat", "Explorador e interfaz", "Ocultar Chat/Teams", "Ocultar Chat/Teams", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0)]),
        new("ui3-alignleft", "Explorador e interfaz", "Alinear Inicio a la izquierda", "Alinear Inicio a la izquierda", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 0)]),
        new("ui3-trackdocs", "Explorador e interfaz", "Desactivar seguimiento de documentos", "Desactivar seguimiento de documentos", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", 0)]),
        new("ui3-trackprogs", "Explorador e interfaz", "Desactivar seguimiento de apps", "Desactivar seguimiento de apps", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0)]),
        new("ui3-endtask", "Explorador e interfaz", "Activar Finalizar tarea", "Activar Finalizar tarea", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1)]),
        new("wu3-drivers", "Windows Update", "Excluir drivers de actualizaciones de calidad", "Excluir drivers de actualizaciones de calidad", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1)]),
        new("wu3-target", "Windows Update", "Activar versión objetivo", "Activar versión objetivo", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "TargetReleaseVersion", 1)]),
        new("wu3-autoreboot", "Windows Update", "Evitar reinicio con usuario conectado", "Evitar reinicio con usuario conectado", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1)]),
        new("wu3-options", "Windows Update", "Notificar antes de descargar", "Notificar antes de descargar", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 2)]),
        new("wu3-featured", "Windows Update", "No instalar software destacado", "No instalar software destacado", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "EnableFeaturedSoftware", 0)]),
        new("wu3-minor", "Windows Update", "Tratar actualizaciones menores como normales", "Tratar actualizaciones menores como normales", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AutoInstallMinorUpdates", 0)]),
        new("wu3-shutdown", "Windows Update", "No mostrar instalar y apagar", "No mostrar instalar y apagar", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAUShutdownOption", 1)]),
        new("wu3-restartnotif", "Windows Update", "Permitir notificaciones de reinicio", "Permitir notificaciones de reinicio", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "SetAutoRestartNotificationDisable", 0)]),
        new("wu3-delivery", "Windows Update", "Delivery Optimization solo LAN", "Delivery Optimization solo LAN", "Recomendado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 1)]),
        new("wu3-storeauto", "Windows Update", "Desactivar descarga automática Store", "Desactivar descarga automática Store", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload", 2)]),
        new("sys3-bsod1", "Sistema", "Mostrar parámetros BSOD", "Mostrar parámetros BSOD", "Opcional", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1)]),
        new("sys3-bsod2", "Sistema", "Ocultar emoticono BSOD", "Ocultar emoticono BSOD", "Opcional", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisableEmoticon", 1)]),
        new("sys3-lock", "Sistema", "Desactivar pantalla de bloqueo", "Desactivar pantalla de bloqueo", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen", 1)]),
        new("sys3-fast", "Sistema", "Desactivar inicio rápido", "Desactivar inicio rápido", "Opcional", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0)]),
        new("sys3-remote", "Sistema", "Desactivar Asistencia remota", "Desactivar Asistencia remota", "Opcional", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0)]),
        new("sys3-error", "Sistema", "Desactivar Windows Error Reporting", "Desactivar Windows Error Reporting", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1)]),
        new("sys3-clipboard", "Sistema", "Desactivar historial del portapapeles", "Desactivar historial del portapapeles", "Opcional", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Clipboard", "EnableClipboardHistory", 0)]),
        new("sys3-clipcloud", "Sistema", "Desactivar sincronización del portapapeles", "Desactivar sincronización del portapapeles", "Recomendado", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Clipboard", "CloudClipboardAutomaticUpload", 0)]),
        new("sys3-toast", "Sistema", "Desactivar notificaciones toast", "Desactivar notificaciones toast", "Avanzado", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0)]),
        new("sec3-autorun", "Seguridad", "Bloquear AutoRun en todas las unidades", "Bloquear AutoRun en todas las unidades", "Recomendado", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDriveTypeAutoRun", 255)]),
        new("sec3-scan", "Seguridad", "Escanear adjuntos con antivirus", "Escanear adjuntos con antivirus", "Recomendado", "Usuario", false, true, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Policies\Attachments", "ScanWithAntiVirus", 3)]),
        new("net3-llmnr", "Red", "Desactivar LLMNR", "Desactivar LLMNR", "Avanzado", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0)]),
        new("net3-ncsi", "Red", "Desactivar sondeo activo NCSI", "Desactivar sondeo activo NCSI", "Avanzado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Services\NlaSvc\Parameters\Internet", "EnableActiveProbing", 0)]),
        new("game3-dvr", "Gaming", "Desactivar Game DVR", "Desactivar Game DVR", "Recomendado", "Usuario", false, true, [A("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0)]),
        // Valores documentados por Win11Debloat (MIT). Ver SOURCES.md.
        new("ai-paint", "IA / Copilot / Recall", "Quitar las funciones de IA de Paint", "Cocreator, relleno y borrado generativos, creador de imágenes y quitar fondo", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableCocreator", 1), A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeFill", 1), A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableImageCreator", 1), A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeErase", 1), A("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableRemoveBackground", 1)]),
        new("ai-notepad", "IA / Copilot / Recall", "Quitar la IA del Bloc de notas", "Oculta reescribir, resumir y el resto de funciones de Copilot", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1)]),
        new("ai-office", "IA / Copilot / Recall", "Desactivar Copilot en Office", "Word, Excel, PowerPoint y OneNote de este usuario", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Office\16.0\Word\Options", "EnableCopilot", 0), A("HKCU", @"Software\Microsoft\Office\16.0\Excel\Options", "EnableCopilot", 0), A("HKCU", @"Software\Microsoft\Office\16.0\PowerPoint\Options", "Enable Copilot in Settings", 0), A("HKCU", @"Software\Microsoft\Office\16.0\OneNote\Options\Copilot", "CopilotEnabled", 0), A("HKCU", @"Software\Microsoft\Office\16.0\OneNote\Options\Copilot", "CopilotNotebooksEnabled", 0), A("HKCU", @"Software\Microsoft\Office\16.0\OneNote\Options\Copilot", "CopilotSkittleEnabled", 0)]),
        new("ai-edge", "IA / Copilot / Recall", "Desactivar la IA de Edge", "Copilot no lee las páginas ni el historial. Edge mostrará que lo administra una organización", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "CopilotPageContext", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "CopilotCDPPageContext", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "Microsoft365CopilotChatIconEnabled", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "EdgeHistoryAISearchEnabled", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "ComposeInlineEnabled", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "GenAILocalFoundationalModelSettings", 1), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "NewTabPageBingChatEnabled", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "BuiltInAIAPIsEnabled", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "AIGenThemesEnabled", 0)]),
        new("ai-chrome", "IA / Copilot / Recall", "Desactivar la IA de Chrome", "Gemini, escritura asistida e historial con IA. Chrome mostrará que lo administra una organización", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "GeminiSettings", 1), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "AIModeSettings", 1), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "GenAILocalFoundationalModelSettings", 1), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "HelpMeWriteSettings", 2), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "HistorySearchSettings", 2), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "TabCompareSettings", 2), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "CreateThemesSettings", 2), A("HKLM", @"SOFTWARE\Policies\Google\Chrome", "DevToolsGenAiSettings", 2)]),
        new("brave-extras", "Privacidad", "Quitar los extras de Brave", "Cartera, VPN, recompensas, noticias, Talk y Leo. Brave mostrará que lo administra una organización", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveWalletDisabled", 1), A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveVPNDisabled", 1), A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveRewardsDisabled", 1), A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveNewsDisabled", 1), A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveTalkDisabled", 1), A("HKLM", @"SOFTWARE\Policies\BraveSoftware\Brave", "BraveAIChatEnabled", 0)]),
        new("ads-settings365", "Anuncios y sugerencias", "Quitar los anuncios de Microsoft 365 en Configuración", "", "Recomendado", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent", 1)]),
        new("ads-storesearch", "Anuncios y sugerencias", "No sugerir aplicaciones de la Store al buscar", "Afecta al buscador del menú Inicio", "Recomendado", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsStoreSuggestionsEnabled", 0)]),
        new("ads-desktopspotlight", "Anuncios y sugerencias", "Quitar Contenido destacado del escritorio", "Retira la opción de fondo que cambia sola y su icono de información", "Opcional", "Usuario", true, false, [A("HKCU", @"Software\Policies\Microsoft\Windows\CloudContent", "DisableSpotlightCollectionOnDesktop", 1)]),
        new("search-cloud", "Privacidad", "No buscar en la nube desde Windows", "El buscador deja de mirar en OneDrive, Outlook y SharePoint", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCloudSearch", 0)]),
        new("explorer-classicmenu", "Explorador e interfaz", "Menú clásico con el botón derecho", "Muestra todas las opciones sin pasar por «Mostrar más opciones»", "Opcional", "Usuario", false, false, [T("HKCU", @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", "")]),
        new("explorer-gallery", "Explorador e interfaz", "Ocultar Galería en el Explorador", "", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0)]),
        new("explorer-home", "Explorador e interfaz", "Ocultar Inicio en el Explorador", "Combínalo con «Abrir Explorador en Este equipo»", "Opcional", "Usuario", false, false, [T("HKCU", @"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "", "CLSID_MSGraphHomeFolder"), A("HKCU", @"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0)]),
        new("explorer-prelaunch", "Explorador e interfaz", "No precargar el Explorador", "Ahorra memoria; la primera ventana puede tardar algo más en abrirse", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShouldPrelaunchFileExplorer", 0)]),
        new("ui-snapassist", "Explorador e interfaz", "No sugerir qué ventana acoplar al lado", "", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SnapAssist", 0)]),
        new("taskbar-lastactive", "Barra de tareas", "Un clic abre la última ventana usada", "En lugar de mostrar las miniaturas de todas las ventanas del programa", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LastActiveClick", 1)]),
        new("taskbar-nevercombine", "Barra de tareas", "No agrupar ventanas y mostrar su nombre", "En todas las pantallas", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarGlomLevel", 2), A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MMTaskbarGlomLevel", 2)]),
        new("start-phonelink", "Inicio", "Quitar Enlace Móvil del menú Inicio", "", "Opcional", "Usuario", false, false, [A("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 0)]),
        new("input-mouseaccel", "Ratón y teclado", "Desactivar la aceleración del ratón", "El puntero recorre siempre la misma distancia. Se nota al volver a iniciar sesión", "Opcional", "Usuario", false, true, [T("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0"), T("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0"), T("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0")]),
        new("input-stickykeys", "Ratón y teclado", "No ofrecer teclas especiales al pulsar Mayús cinco veces", "Se nota al volver a iniciar sesión", "Opcional", "Usuario", false, true, [T("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506")]),
        new("system-standbynet", "Sistema", "Sin red en suspensión", "Evita que un portátil gaste batería conectado mientras duerme", "Opcional", "Equipo", true, true, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Power\PowerSettings\f15576e8-98b7-4186-b944-eafa664402d9", "ACSettingIndex", 0), A("HKLM", @"SOFTWARE\Policies\Microsoft\Power\PowerSettings\f15576e8-98b7-4186-b944-eafa664402d9", "DCSettingIndex", 0)]),
        new("system-deviceapps", "Sistema", "No descargar programas de fabricantes al conectar dispositivos", "Por ejemplo, los de ratones y teclados. Los controladores se siguen instalando", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1)]),
        new("system-wpbt", "Sistema", "Bloquear programas que instala la placa base", "Algunos fabricantes reinstalan su software desde la BIOS en cada arranque", "Avanzado", "Equipo", true, true, [A("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1)]),
        new("wu-asap", "Windows Update", "No recibir novedades antes que el resto", "Desactiva «Obtener las últimas actualizaciones en cuanto estén disponibles»", "Opcional", "Equipo", true, false, [A("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "IsContinuousInnovationOptedIn", 0)]),
    ];

    private static RegAction A(string hive, string path, string name, int value) => new(hive, path, name, value);
    private static RegAction T(string hive, string path, string name, string text) => new(hive, path, name, 0, text);

    private readonly Dictionary<string, Def> _unique = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);

    public TweakService()
    {
        // Varias entradas cambian exactamente los mismos valores. Se muestra solo la primera, y los ID
        // repetidos quedan como alias para que los perfiles y favoritos antiguos sigan funcionando.
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in _defs)
        {
            var signature = string.Join("|", d.Actions.Select(a => $"{ValueKey(a.Hive, a.Path, a.Name)}={a.Expected}").Order(StringComparer.OrdinalIgnoreCase));
            if (seen.TryAdd(signature, d.Id)) _unique[d.Id] = d;
            else _aliases[d.Id] = seen[signature];
        }
    }

    public string Canonical(string id) => _aliases.GetValueOrDefault(id, id);

    public List<TweakOption> CreateOptions()
    {
        var options = _unique.Values.Select(d =>
        {
            var compatibility = GetCompatibility(d);
            return new TweakOption
            {
                Id = d.Id, Category = d.Category, Name = d.Name, Description = d.Description, Risk = d.Risk,
                Scope = d.Scope, RequiresAdmin = d.Actions.Any(NeedsAdmin), RequiresRestart = d.Restart,
                IsSupported = compatibility.Supported, CompatibilityNote = compatibility.Note
            };
        }).ToList();
        Refresh(options);
        return options;
    }

    public void Refresh(IEnumerable<TweakOption> options)
    {
        var originals = Originals(LoadBackup());
        foreach (var option in options)
        {
            if (!_unique.TryGetValue(option.Id, out var d)) continue;
            var compatibility = GetCompatibility(d);
            option.Status = compatibility.Supported ? (IsApplied(d) ? "Aplicado" : "Sin aplicar") : compatibility.Status;
            option.CanRestore = d.Actions.All(a => originals.ContainsKey(ValueKey(a.Hive, a.Path, a.Name)));
            option.IsSelected = false;
        }
    }

    private static (bool Supported, string Status, string Note) GetCompatibility(Def d) => d.Id switch
    {
        "ai-copilot" => (false, "Obsoleto", "Microsoft ha retirado esta directiva; ya no tiene efecto."),
        // Si ya está aplicado se deja disponible, para poder restaurarlo.
        "ai-chrome" when !IsApplied(d) && !HasApp("chrome.exe") => (false, "No disponible", "Chrome no está instalado."),
        "brave-extras" when !IsApplied(d) && !HasApp("brave.exe") => (false, "No disponible", "Brave no está instalado."),
        _ => (true, "", "")
    };

    private static bool HasApp(string exe)
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\";
        using var machine = Registry.LocalMachine.OpenSubKey(path + exe);
        using var user = Registry.CurrentUser.OpenSubKey(path + exe);
        return machine is not null || user is not null;
    }

    /// <summary>Qué escribe el ajuste exactamente, con el valor de ahora y el que había antes de aplicarlo.</summary>
    public string Describe(string id)
    {
        var originals = Originals(LoadBackup());
        static string Show(object? value) => value switch { null => "no existe", "" => "(vacío)", _ => value.ToString()! };
        return string.Join(Environment.NewLine + Environment.NewLine, _unique[id].Actions.Select(a =>
        {
            var lines = new List<string> { $@"{a.Hive}\{a.Path}", $"  Valor:     {(a.Name.Length == 0 ? "(Predeterminado)" : a.Name)}", $"  Ahora:     {Show(ReadValue(a))}", $"  Activado:  {Show(a.Expected)}" };
            if (originals.TryGetValue(ValueKey(a.Hive, a.Path, a.Name), out var original)) lines.Add($"  Original:  {(original.Existed ? Show(original.Value) : "no existía")}");
            else if (Equals(ReadValue(a), a.Expected)) lines.Add($"  Al desactivar: {(WindowsDefault(a) is { } normal ? Show(normal) : "se quita")} (valor normal de Windows)");
            return string.Join(Environment.NewLine, lines);
        }));
    }

    /// <summary>El Explorador y la barra de tareas leen estos ajustes al arrancar.</summary>
    public bool NeedsExplorerRestart(TweakOption option) => !option.RequiresRestart && _unique[option.Id].Actions.Any(a =>
        a.Path.Contains(@"\CurrentVersion\Explorer", StringComparison.OrdinalIgnoreCase) || a.Path.Contains(@"\CLSID\", StringComparison.OrdinalIgnoreCase) || a.Path.Contains(@"\CurrentVersion\Start\", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Aplica y restaura ajustes en una sola operación. Los valores de equipo se escriben con una única
    /// solicitud de administrador y el resultado se comprueba releyendo el Registro.
    /// </summary>
    public async Task<(int Ok, int Failed, string Details)> ChangeAsync(IReadOnlyCollection<TweakOption> apply, IReadOnlyCollection<TweakOption> restore)
    {
        var backup = LoadBackup();
        var messages = new List<string>();
        var errors = new Dictionary<TweakOption, string>();
        var tokens = new List<string>();
        var ok = 0;

        foreach (var option in apply)
        {
            var d = _unique[option.Id];
            try
            {
                if (d.Actions.FirstOrDefault(a => HasForeignType(a)) is { } foreign) throw new InvalidOperationException($"{foreign.Name} tiene un tipo de dato inesperado y no se modifica.");
                SaveOriginalIfNeeded(backup, d);
                SaveBackup(backup); // antes de escribir: si algo se interrumpe, el original no se pierde
                foreach (var a in d.Actions.Where(a => !NeedsAdmin(a))) WriteValue(a, a.Expected);
                for (var i = 0; i < d.Actions.Length; i++) if (NeedsAdmin(d.Actions[i])) tokens.Add($"{d.Id}#{i}={d.Actions[i].Value}");
            }
            catch (Exception ex) { errors[option] = Explain(ex); }
        }

        var originals = Originals(backup);
        foreach (var option in restore)
        {
            var d = _unique[option.Id];
            try
            {
                for (var i = 0; i < d.Actions.Length; i++)
                {
                    var a = d.Actions[i];
                    var original = OriginalOrDefault(originals, a);
                    if (original.Existed && (original.Value is null || NeedsAdmin(a) && original.Dword is null)) throw new InvalidOperationException($"el valor original de {a.Name} es de un tipo que no se puede restaurar.");
                    if (!NeedsAdmin(a)) WriteValue(a, original.Existed ? original.Value : null);
                    else tokens.Add($"{d.Id}#{i}={(original.Existed ? original.Dword.ToString() : "-")}");
                }
            }
            catch (Exception ex) { errors[option] = Explain(ex); }
        }

        string? elevationError = null;
        if (tokens.Count > 0) elevationError = await RunElevatedAsync(tokens);

        foreach (var option in apply)
        {
            if (!errors.ContainsKey(option) && !IsApplied(_unique[option.Id])) errors[option] = elevationError ?? "Windows no ha aceptado el cambio.";
            if (!errors.ContainsKey(option)) ok++;
        }
        foreach (var option in restore)
        {
            var d = _unique[option.Id];
            if (!errors.ContainsKey(option) && !d.Actions.All(a => OriginalOrDefault(originals, a) is var o && Equals(ReadValue(a), o.Existed ? o.Value : null)))
                errors[option] = elevationError ?? "Windows no ha aceptado el cambio.";
            if (errors.ContainsKey(option)) continue;
            ok++;
            foreach (var a in d.Actions) Forget(backup, ValueKey(a.Hive, a.Path, a.Name));
        }

        SaveBackup(backup);
        Refresh(apply.Concat(restore));
        foreach (var (option, message) in errors)
        {
            messages.Add($"{option.Name}: {message}");
            if (!option.IsApplied) option.Status = "Error";
        }
        return (ok, errors.Count, string.Join(Environment.NewLine, messages));
    }

    private static string Explain(Exception ex) => ex is UnauthorizedAccessException or System.Security.SecurityException
        ? "Windows protege esta clave del Registro y no deja cambiarla." : ex.Message;

    public enum RestoreProtection { Available, Off, BlockedByPolicy }

    public static RestoreProtection GetRestoreProtection()
    {
        using var policy = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore");
        if (policy?.GetValue("DisableSR") is 1) return RestoreProtection.BlockedByPolicy;
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore");
        return key?.GetValue("RPSessionInterval") is 0 ? RestoreProtection.Off : RestoreProtection.Available;
    }

    /// <summary>
    /// Códigos: 0 creado, 2 error al crear, 3 no se creó ninguno nuevo, 4 error al activar la protección.
    /// Checkpoint-Computer termina bien aunque no cree nada (Windows solo admite uno cada 24 horas), así que se compara el último número.
    /// </summary>
    internal static string RestorePointScript(bool enableProtection) =>
        "$ErrorActionPreference='Stop';"
        + (enableProtection ? "try{Enable-ComputerRestore -Drive ($env:SystemDrive+'\\')}catch{exit 4};" : "")
        + "function Last{$p=Get-ComputerRestorePoint|Sort-Object SequenceNumber|Select-Object -Last 1;if($p){$p.SequenceNumber}else{0}};"
        + "try{$a=Last;Checkpoint-Computer -Description 'Decyber Tools' -RestorePointType 'MODIFY_SETTINGS' -WarningAction SilentlyContinue;if((Last) -eq $a){exit 3};exit 0}catch{exit 2}";

    public async Task<(bool Success, string Message)> CreateRestorePointAsync(bool enableProtection = false)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{RestorePointScript(enableProtection)}\"",
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
            };
            using var p = Process.Start(psi)!; await p.WaitForExitAsync();
            return p.ExitCode switch
            {
                0 => (true, "Punto de restauración creado."),
                3 => (false, "No se ha creado uno nuevo. Windows solo admite un punto cada 24 horas: si ya hay uno de hoy, puedes usar ese."),
                4 => (false, "No se pudo activar la Protección del sistema. Actívala a mano: busca «Crear un punto de restauración» en el menú Inicio."),
                _ => (false, "Windows no pudo crear el punto de restauración. Comprueba que la unidad del sistema tenga espacio libre y que la Protección del sistema esté activada.")
            };
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return (false, "Operación cancelada en UAC."); }
        catch (Exception ex) { return (false, ex.Message); }
    }

    private static bool IsApplied(Def d) => d.Actions.All(a => Equals(ReadValue(a), a.Expected));

    /// <summary>Valores de equipo y directivas del usuario: Windows solo deja que un administrador escriba en ellas.</summary>
    private static bool NeedsAdmin(RegAction a) => a.Hive == "HKLM"
        || a.Path.StartsWith(@"Software\Policies\", StringComparison.OrdinalIgnoreCase)
        || a.Path.StartsWith(@"Software\Microsoft\Windows\CurrentVersion\Policies\", StringComparison.OrdinalIgnoreCase);

    private static RegistryKey Root(string hive) => hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
    private static object? ReadValue(RegAction a) { using var key = Root(a.Hive).OpenSubKey(a.Path); return key?.GetValue(a.Name); }
    private static int? ReadDword(RegAction a) => ReadValue(a) as int?;
    private static bool HasForeignType(RegAction a) => ReadValue(a) is { } value && value.GetType() != a.Expected.GetType();

    /// <summary>Escribe un número o un texto, o elimina el valor si es null.</summary>
    private static void WriteValue(RegAction a, object? value) => WriteValue(Root(a.Hive), a, value);
    private static void WriteValue(RegistryKey root, RegAction a, object? value)
    {
        if (value is not null) { using var key = root.CreateSubKey(a.Path, true); key.SetValue(a.Name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String); return; }
        using (var key = root.OpenSubKey(a.Path, true)) key?.DeleteValue(a.Name, false);
        // Una clase vacía del usuario taparía la de Windows: al restaurar tiene que desaparecer entera.
        for (var path = a.Path; path.Contains(@"\CLSID\{", StringComparison.OrdinalIgnoreCase); path = path[..path.LastIndexOf('\\')])
        {
            using (var key = root.OpenSubKey(path)) { if (key is null) continue; if (key.ValueCount > 0 || key.SubKeyCount > 0) break; }
            root.DeleteSubKey(path, false);
        }
    }

    // ---- Parte elevada -------------------------------------------------------------------------

    public const string ElevatedArgument = "--aplicar-tweaks";

    /// <summary>
    /// La aplicación se relanza a sí misma como administrador y le pasa solo ID, índice y número. No se usa
    /// un script temporal porque cualquier programa del usuario podría modificarlo antes de ejecutarse.
    /// </summary>
    private static async Task<string?> RunElevatedAsync(List<string> tokens)
    {
        try
        {
            var psi = new ProcessStartInfo { FileName = Environment.ProcessPath!, UseShellExecute = true, Verb = "runas", Arguments = $"{ElevatedArgument} {CurrentSid()} " + string.Join(" ", tokens) };
            using var process = Process.Start(psi)!;
            await process.WaitForExitAsync();
            return process.ExitCode == 0 ? null : "no se pudo escribir en la configuración del equipo.";
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return "cancelado en la solicitud de administrador."; }
        catch (Exception ex) { return ex.Message; }
    }

    private static string CurrentSid() { using var identity = System.Security.Principal.WindowsIdentity.GetCurrent(); return identity.User!.Value; }

    /// <summary>
    /// Se ejecuta ya elevado. Solo admite valores protegidos que estén definidos en esta lista. El primer argumento
    /// es el SID de quien pidió el cambio: si el permiso lo da otra cuenta, HKCU sería el de esa otra cuenta.
    /// </summary>
    public int RunElevatedChanges(IEnumerable<string> arguments)
    {
        var list = arguments.ToList();
        if (list.Count == 0 || !System.Text.RegularExpressions.Regex.IsMatch(list[0], @"^S-1-[0-9-]{3,180}$")) return 1;
        var failures = 0;
        foreach (var token in list.Skip(1))
        {
            try
            {
                var (action, value) = ParseToken(token);
                if (action.Hive == "HKLM") { WriteValue(action, value); continue; }
                using var user = Registry.Users.OpenSubKey(list[0], true) ?? throw new InvalidOperationException("Usuario no cargado.");
                WriteValue(user, action, value);
            }
            catch { failures++; }
        }
        return failures == 0 ? 0 : 1;
    }

    private (RegAction Action, int? Value) ParseToken(string token)
    {
        var match = System.Text.RegularExpressions.Regex.Match(token, @"^([a-z0-9-]+)#(\d{1,2})=(-|-?\d{1,10})$");
        if (!match.Success || !_unique.TryGetValue(match.Groups[1].Value, out var d)) throw new ArgumentException("Cambio no reconocido.");
        var index = int.Parse(match.Groups[2].Value);
        if (index >= d.Actions.Length || !NeedsAdmin(d.Actions[index])) throw new ArgumentException("Cambio no permitido.");
        return (d.Actions[index], match.Groups[3].Value == "-" ? null : int.Parse(match.Groups[3].Value));
    }

    // ---- Copia de los valores originales ---------------------------------------------------------

    private static string ValueKey(string hive, string path, string name) => $"{hive}\\{path}\\{name}".ToUpperInvariant();

    /// <summary>Original de cada valor. Si se guardó más de una vez, el bueno es el primero.</summary>
    private static Dictionary<string, RegistryBackup> Originals(Dictionary<string, List<RegistryBackup>> backup)
    {
        var result = new Dictionary<string, RegistryBackup>();
        foreach (var entry in backup.Values.SelectMany(x => x)) result.TryAdd(ValueKey(entry.Hive, entry.Path, entry.Name), entry);
        return result;
    }

    private static RegistryBackup OriginalOrDefault(Dictionary<string, RegistryBackup> originals, RegAction a) =>
        originals.TryGetValue(ValueKey(a.Hive, a.Path, a.Name), out var original) ? original
            : WindowsDefault(a) is { } value ? new RegistryBackup { Hive = a.Hive, Path = a.Path, Name = a.Name, Existed = true, Dword = value as int?, Text = value as string }
            : new RegistryBackup { Hive = a.Hive, Path = a.Path, Name = a.Name };

    /// <summary>
    /// Valor normal de Windows para los ajustes que ya estaban activados y no tienen copia. Null significa quitarlo.
    /// Las directivas siempre se quitan. También los valores que Windows no trae y los que al ponerse a 1
    /// encenderían algo que de fábrica no está encendido, como el historial del portapapeles o el reconocimiento de voz en línea.
    /// </summary>
    private static object? WindowsDefault(RegAction a)
    {
        if (a.Path.Contains(@"\Policies\", StringComparison.OrdinalIgnoreCase) || a.Path.Contains(@"\CLSID\", StringComparison.OrdinalIgnoreCase) || a.Path.Contains(@"\Office\", StringComparison.OrdinalIgnoreCase)) return null;
        return a.Name switch
        {
            "Hidden" or "LaunchTo" or "SearchboxTaskbarMode" => 2,
            "VisualFXSetting" or "GameDVR_FSEBehaviorMode" or "TaskbarGlomLevel" or "MMTaskbarGlomLevel" => 0,
            "HwSchMode" => 1,
            "MinAnimate" or "MouseSpeed" => "1",
            "MouseThreshold1" => "6",
            "MouseThreshold2" => "10",
            "Flags" => "510",
            "HasAccepted" or "EnableClipboardHistory" or "CloudClipboardAutomaticUpload" or "IsContinuousInnovationOptedIn" or "SlideshowEnabled"
                or "NumberOfSIUFInPeriod" or "StartupDelayInMSec" or "LastActiveClick" or "DisableWpbtExecution" or "PowerThrottlingOff"
                or "DisplayParameters" or "DisableEmoticon" or "DisableClickToDo" or "ShouldPrelaunchFileExplorer" => null,
            _ => a.Expected switch { 0 => 1, 1 => 0, _ => null }
        };
    }

    private static void SaveOriginalIfNeeded(Dictionary<string, List<RegistryBackup>> backup, Def d)
    {
        var known = Originals(backup);
        var missing = d.Actions.Where(a => !known.ContainsKey(ValueKey(a.Hive, a.Path, a.Name)))
            .Select(a => new RegistryBackup { Hive = a.Hive, Path = a.Path, Name = a.Name, Existed = ReadValue(a) is not null, Dword = ReadDword(a), Text = ReadValue(a) as string }).ToList();
        if (missing.Count == 0) return;
        if (backup.TryGetValue(d.Id, out var list)) list.AddRange(missing); else backup[d.Id] = missing;
    }

    private static void Forget(Dictionary<string, List<RegistryBackup>> backup, string key)
    {
        foreach (var (id, list) in backup.ToList())
        {
            list.RemoveAll(x => ValueKey(x.Hive, x.Path, x.Name) == key);
            if (list.Count == 0) backup.Remove(id);
        }
    }

    private Dictionary<string, List<RegistryBackup>> LoadBackup()
    { try { return File.Exists(BackupPath) ? JsonSerializer.Deserialize<Dictionary<string, List<RegistryBackup>>>(File.ReadAllText(BackupPath)) ?? [] : []; } catch { return []; } }
    private void SaveBackup(Dictionary<string, List<RegistryBackup>> data)
    { Directory.CreateDirectory(_folder); File.WriteAllText(BackupPath, JsonSerializer.Serialize(data, JsonOptions)); }

    public sealed class RegistryBackup
    {
        public string Hive { get; set; } = ""; public string Path { get; set; } = ""; public string Name { get; set; } = "";
        public bool Existed { get; set; } public int? Dword { get; set; } public string? Text { get; set; }
        [System.Text.Json.Serialization.JsonIgnore] public object? Value => Dword is { } number ? number : Text;
    }
}
