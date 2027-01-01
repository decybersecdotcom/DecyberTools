using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json;
using Microsoft.Win32;
using DecyberTools.Models;
using DecyberTools.Services;
using System.IO;

namespace DecyberTools;

public partial class MainWindow : Window
{
    private readonly WingetService _winget = new();
    private readonly StorageService _storage = new();
    private readonly TweakService _tweaks = new();
    private readonly WindowsImprovementService _improvements = new();
    private string _improvementId = "";
    private readonly RepairService _repairs = new();
    private readonly StringBuilder _log = new();
    private AppSettings _settings;
    private bool _busy;
    private bool _installedLoaded;
    private SoftwareItem? _contextCatalogItem;
    private PackageUpdate? _contextUpdateItem;
    private readonly HashSet<string> _ignoredUpdateApps;
    private readonly HashSet<string> _ignoredUpdateVersions;
    private bool _queuePaused;
    private bool _queueCancelled;
public ObservableCollection<PackageUpdate> Updates { get; } = new();
    public ObservableCollection<SoftwareItem> Catalog { get; } = new();
    public ObservableCollection<SoftwareItem> SearchResults { get; } = new();
    public ObservableCollection<InstalledPackage> InstalledPackages { get; } = new();
    public ObservableCollection<HistoryEntry> History { get; } = new();
    public ObservableCollection<TweakOption> TweakOptions { get; } = new();
    public ObservableCollection<RepairAction> RepairActions { get; } = new();
    public ObservableCollection<OperationItem> Operations { get; } = new();
    public ObservableCollection<TcpImprovementItem> TcpSettings { get; } = new();
    public ObservableCollection<WindowsOptimizationItem> WindowsOptimizations { get; } = new();
    public ICollectionView CatalogView { get; }
    public ICollectionView InstalledView { get; }
    public ICollectionView TweakView { get; }

    public MainWindow()
    {
        InitializeComponent();
        TcpSettingsGrid.ItemsSource = TcpSettings;
        BuildTcpSettings();
        BuildWindowsOptimizations();
        _settings = _storage.LoadSettings();
        _ignoredUpdateApps = _storage.LoadIgnoredUpdateApps();
        _ignoredUpdateVersions = _storage.LoadIgnoredUpdateVersions();
        LoadCatalog();
        CatalogView = CollectionViewSource.GetDefaultView(Catalog);
        CatalogView.Filter = FilterCatalog;
        InstalledView = CollectionViewSource.GetDefaultView(InstalledPackages);
        InstalledView.Filter = FilterInstalled;
        foreach (var entry in _storage.LoadHistory().OrderByDescending(x => x.Date)) History.Add(entry);
        var favoriteIds = _storage.LoadTweakFavorites();
        foreach (var option in _tweaks.CreateOptions())
        {
            option.IsFavorite = favoriteIds.Contains(option.Id);
            option.PropertyChanged += TweakOption_PropertyChanged;
            TweakOptions.Add(option);
        }
        foreach (var action in _repairs.CreateActions()) RepairActions.Add(action);
        TweakView = CollectionViewSource.GetDefaultView(TweakOptions);
        TweakView.Filter = FilterTweaks;
        DataContext = this;
        ApplySettingsToUi();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        App.WriteLog("MainWindow V0.9 Loaded.");
        StatusText.Text = "Comprobando WinGet…";
        await Task.Yield();
        try
        {
            var (found, version) = await _winget.CheckWingetAsync();
            if (!found)
            {
                WingetStatusText.Text = "WinGet no encontrado";
                StatusText.Text = "WinGet no está disponible. Instala o actualiza App Installer.";
                return;
            }
            WingetStatusText.Text = $"WinGet conectado · {version}";
            RefreshTweaksUi();
            StatusText.Text = "Comprobando aplicaciones del catálogo…";
            await RefreshCatalogStatusAsync();
            if (_settings.CheckUpdatesOnStartup) await RefreshUpdatesAsync();
            else StatusText.Text = "Preparado.";
        }
        catch (Exception ex)
        {
            App.WriteLog("ERROR inicio: " + ex);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR inicio: {ex}");
            WingetStatusText.Text = "WinGet: error de comprobación";
            StatusText.Text = "La aplicación arrancó, pero hubo un error al comprobar WinGet. Consulta el registro.";
        }
    }

    private void LoadCatalog()
    {
        AddCatalog("Google Chrome", "Google.Chrome", "Navegadores", "Navegador de Google", "🌐");
        AddCatalog("Opera", "Opera.Opera", "Navegadores", "Navegador alternativo", "🌐");
        AddCatalog("Mozilla Firefox", "Mozilla.Firefox", "Navegadores", "Navegador libre de Mozilla", "🦊");
        AddCatalog("Microsoft Edge", "Microsoft.Edge", "Navegadores", "Navegador de Microsoft", "🌐");
        AddCatalog("Brave", "Brave.Brave", "Navegadores", "Navegador centrado en privacidad", "🦁");
        AddCatalog("Vivaldi", "Vivaldi.Vivaldi", "Navegadores", "Navegador altamente configurable", "🌐");
        AddCatalog("Zoom", "Zoom.Zoom", "Comunicación", "Videoconferencias", "📹");
        AddCatalog("Discord", "Discord.Discord", "Comunicación", "Chat de voz y texto", "💬");
        AddCatalog("Microsoft Teams", "Microsoft.Teams", "Comunicación", "Reuniones y colaboración", "👥");
        AddCatalog("Pidgin", "Pidgin.Pidgin", "Comunicación", "Cliente multiprotocolo de mensajería", "💬");
        AddCatalog("Mozilla Thunderbird", "Mozilla.Thunderbird", "Comunicación", "Cliente de correo de Mozilla", "✉️");
        AddCatalog("Trillian", "CeruleanStudios.Trillian", "Comunicación", "Cliente de mensajería instantánea", "💬");
        AddCatalog("Telegram Desktop", "Telegram.TelegramDesktop", "Comunicación", "Cliente de Telegram para Windows", "✈️");
        AddCatalog("iTunes", "Apple.iTunes", "Multimedia", "Gestor de música y dispositivos Apple", "🎵");
        AddCatalog("VLC media player", "VideoLAN.VLC", "Multimedia", "Reproductor multimedia", "🎬");
        AddCatalog("AIMP", "AIMP.AIMP", "Multimedia", "Reproductor de música", "🎵");
        AddCatalog("foobar2000", "PeterPawlowski.foobar2000", "Multimedia", "Reproductor de audio avanzado", "🎧");
        AddCatalog("Winamp", "Winamp.Winamp", "Multimedia", "Reproductor multimedia clásico", "🎵");
        AddCatalog("MusicBee", "MusicBee.MusicBee", "Multimedia", "Gestor y reproductor musical", "🎶");
        AddCatalog("Audacity", "Audacity.Audacity", "Multimedia", "Editor de audio", "🎙️");
        AddCatalog("K-Lite Codec Pack Full", "CodecGuide.K-LiteCodecPack.Full", "Multimedia", "Códecs de audio y vídeo", "🎞️");
        AddCatalog("GOM Player", "GOMLab.GOMPlayer", "Multimedia", "Reproductor de vídeo", "🎬");
        AddCatalog("Spotify", "Spotify.Spotify", "Multimedia", "Cliente de Spotify", "🎵");
        AddCatalog("MediaMonkey", "Ventis.MediaMonkey", "Multimedia", "Organizador y reproductor musical", "🎶");
        AddCatalog("HandBrake", "HandBrake.HandBrake", "Multimedia", "Conversor de vídeo", "🎞️");
        AddCatalog("OBS Studio", "OBSProject.OBSStudio", "Multimedia", "Grabación y retransmisión de vídeo", "🎥");
        AddCatalog(".NET Desktop Runtime 8 x64", "Microsoft.DotNet.DesktopRuntime.8", "Runtimes .NET", "Runtime de escritorio .NET 8", "🧩");
        AddCatalog(".NET Desktop Runtime 9 x64", "Microsoft.DotNet.DesktopRuntime.9", "Runtimes .NET", "Runtime de escritorio .NET 9", "🧩");
        AddCatalog(".NET Desktop Runtime 10 x64", "Microsoft.DotNet.DesktopRuntime.10", "Runtimes .NET", "Runtime de escritorio .NET 10", "🧩");
        AddCatalog("ASP.NET Core Runtime 8 x64", "Microsoft.DotNet.AspNetCore.8", "Runtimes .NET", "Runtime ASP.NET Core 8", "🧩");
        AddCatalog("ASP.NET Core Runtime 9 x64", "Microsoft.DotNet.AspNetCore.9", "Runtimes .NET", "Runtime ASP.NET Core 9", "🧩");
        AddCatalog("ASP.NET Core Runtime 10 x64", "Microsoft.DotNet.AspNetCore.10", "Runtimes .NET", "Runtime ASP.NET Core 10", "🧩");
        AddCatalog(".NET SDK 8", "Microsoft.DotNet.SDK.8", "Runtimes .NET", "SDK de .NET 8", "🧩");
        AddCatalog(".NET SDK 9", "Microsoft.DotNet.SDK.9", "Runtimes .NET", "SDK de .NET 9", "🧩");
        AddCatalog(".NET SDK 10", "Microsoft.DotNet.SDK.10", "Runtimes .NET", "SDK de .NET 10", "🧩");
        AddCatalog("Java Temurin JRE 8 x64", "EclipseAdoptium.Temurin.8.JRE", "Java", "Java Runtime Temurin 8", "☕");
        AddCatalog("Java Temurin JRE 11 x64", "EclipseAdoptium.Temurin.11.JRE", "Java", "Java Runtime Temurin 11", "☕");
        AddCatalog("Java Temurin JRE 17 x64", "EclipseAdoptium.Temurin.17.JRE", "Java", "Java Runtime Temurin 17", "☕");
        AddCatalog("Java Temurin JRE 21 x64", "EclipseAdoptium.Temurin.21.JRE", "Java", "Java Runtime Temurin 21", "☕");
        AddCatalog("Java Temurin JRE 25 x64", "EclipseAdoptium.Temurin.25.JRE", "Java", "Java Runtime Temurin 25", "☕");
        AddCatalog("JDK Temurin 8 x64", "EclipseAdoptium.Temurin.8.JDK", "Java", "Java Development Kit Temurin 8", "☕");
        AddCatalog("JDK Temurin 11 x64", "EclipseAdoptium.Temurin.11.JDK", "Java", "Java Development Kit Temurin 11", "☕");
        AddCatalog("JDK Temurin 17 x64", "EclipseAdoptium.Temurin.17.JDK", "Java", "Java Development Kit Temurin 17", "☕");
        AddCatalog("JDK Temurin 21 x64", "EclipseAdoptium.Temurin.21.JDK", "Java", "Java Development Kit Temurin 21", "☕");
        AddCatalog("JDK Temurin 25 x64", "EclipseAdoptium.Temurin.25.JDK", "Java", "Java Development Kit Temurin 25", "☕");
        AddCatalog("Amazon Corretto JDK 8", "Amazon.Corretto.8.JDK", "Java", "Amazon Corretto JDK 8", "☕");
        AddCatalog("Amazon Corretto JDK 11", "Amazon.Corretto.11.JDK", "Java", "Amazon Corretto JDK 11", "☕");
        AddCatalog("Amazon Corretto JDK 17", "Amazon.Corretto.17.JDK", "Java", "Amazon Corretto JDK 17", "☕");
        AddCatalog("Amazon Corretto JDK 21", "Amazon.Corretto.21.JDK", "Java", "Amazon Corretto JDK 21", "☕");
        AddCatalog("Amazon Corretto JDK 25", "Amazon.Corretto.25.JDK", "Java", "Amazon Corretto JDK 25", "☕");
        AddCatalog("Krita", "KDE.Krita", "Imagen", "Programa de pintura digital", "🎨");
        AddCatalog("Blender", "BlenderFoundation.Blender", "Imagen", "Suite de creación 3D", "🧊");
        AddCatalog("Paint.NET", "dotPDN.PaintDotNet", "Imagen", "Editor de imágenes", "🖼️");
        AddCatalog("GIMP", "GIMP.GIMP.3", "Imagen", "Editor de imágenes de código abierto", "🖼️");
        AddCatalog("IrfanView", "IrfanSkiljan.IrfanView", "Imagen", "Visor de imágenes ligero", "🖼️");
        AddCatalog("XnView Classic", "XnSoft.XnView.Classic", "Imagen", "Visor y organizador de imágenes", "🖼️");
        AddCatalog("Inkscape", "Inkscape.Inkscape", "Imagen", "Editor de gráficos vectoriales", "✒️");
        AddCatalog("FastStone Image Viewer", "FastStone.Viewer", "Imagen", "Visor de imágenes", "🖼️");
        AddCatalog("Greenshot", "Greenshot.Greenshot", "Imagen", "Herramienta de capturas", "📸");
        AddCatalog("ShareX", "ShareX.ShareX", "Imagen", "Capturas y automatización", "📸");
        AddCatalog("Foxit PDF Reader", "Foxit.FoxitReader", "Documentos", "Lector de PDF", "📄");
        AddCatalog("LibreOffice", "TheDocumentFoundation.LibreOffice", "Documentos", "Suite ofimática libre", "📚");
        AddCatalog("SumatraPDF", "SumatraPDF.SumatraPDF", "Documentos", "Lector PDF ligero", "📄");
        AddCatalog("CutePDF Writer", "AcroSoftware.CutePDFWriter", "Documentos", "Impresora virtual PDF", "📄");
        AddCatalog("Apache OpenOffice", "Apache.OpenOffice", "Documentos", "Suite ofimática libre", "📚");
        AddCatalog("Malwarebytes", "Malwarebytes.Malwarebytes", "Seguridad", "Antimalware", "🛡️");
        AddCatalog("Avast Free Antivirus", "Avast.FreeAntivirus", "Seguridad", "Antivirus gratuito", "🛡️");
        AddCatalog("AVG Antivirus Free", "AVG.Antivirus", "Seguridad", "Antivirus gratuito", "🛡️");
        AddCatalog("Spybot Search & Destroy", "SaferNetworking.Spybot", "Seguridad", "Antispyware", "🛡️");
        AddCatalog("Avira Free Security", "Avira.FreeSecurity", "Seguridad", "Suite de seguridad", "🛡️");
        AddCatalog("SUPERAntiSpyware", "SUPERAntiSpyware.SUPERAntiSpyware", "Seguridad", "Antispyware", "🛡️");
        AddCatalog("qBittorrent", "qBittorrent.qBittorrent", "Compartir archivos", "Cliente BitTorrent", "🧲");
        AddCatalog("Dropbox", "Dropbox.Dropbox", "Nube", "Sincronización en la nube", "☁️");
        AddCatalog("Google Drive", "Google.GoogleDrive", "Nube", "Sincronización de Google Drive", "☁️");
        AddCatalog("Microsoft OneDrive", "Microsoft.OneDrive", "Nube", "Sincronización de OneDrive", "☁️");
        AddCatalog("SugarSync", "SugarSync.SugarSync", "Nube", "Copia y sincronización online", "☁️");
        AddCatalog("Evernote", "Evernote.Evernote", "Otros", "Notas y organización", "📝");
        AddCatalog("Google Earth Pro", "Google.GoogleEarthPro", "Otros", "Globo terráqueo y mapas", "🌍");
        AddCatalog("Steam", "Valve.Steam", "Gaming", "Cliente de Steam", "🎮");
        AddCatalog("Epic Games Launcher", "EpicGames.EpicGamesLauncher", "Gaming", "Tienda y launcher de Epic", "🎮");
        AddCatalog("KeePass 2", "DominikReichl.KeePass", "Seguridad", "Gestor de contraseñas", "🔐");
        AddCatalog("Everything", "voidtools.Everything", "Utilidades", "Buscador de archivos ultrarrápido", "🔎");
        AddCatalog("NVDA", "NVAccess.NVDA", "Accesibilidad", "Lector de pantalla", "♿");
        AddCatalog("AnyDesk", "AnyDeskSoftwareGmbH.AnyDesk", "Utilidades", "Escritorio remoto", "🖥️");
        AddCatalog("TeamViewer", "TeamViewer.TeamViewer", "Utilidades", "Acceso remoto", "🖥️");
        AddCatalog("ImgBurn", "LIGHTNINGUK.ImgBurn", "Utilidades", "Grabación de discos", "💿");
        AddCatalog("RealVNC Viewer", "RealVNC.VNCViewer", "Utilidades", "Visor VNC", "🖥️");
        AddCatalog("TightVNC", "GlavSoft.TightVNC", "Utilidades", "Escritorio remoto VNC", "🖥️");
        AddCatalog("TeraCopy", "CodeSector.TeraCopy", "Utilidades", "Copia avanzada de archivos", "📁");
        AddCatalog("CDBurnerXP", "Canneverbe.CDBurnerXP", "Utilidades", "Grabación de discos", "💿");
        AddCatalog("Revo Uninstaller", "RevoUninstaller.RevoUninstaller", "Utilidades", "Desinstalador avanzado", "🧹");
        AddCatalog("Launchy", "JoshKarlin.Launchy", "Utilidades", "Lanzador mediante teclado", "🚀");
        AddCatalog("WinDirStat", "WinDirStat.WinDirStat", "Utilidades", "Analizador de espacio en disco", "💽");
        AddCatalog("WizTree", "AntibodySoftware.WizTree", "Utilidades", "Analizador de espacio en disco", "💽");
        AddCatalog("Glary Utilities", "Glarysoft.GlaryUtilities", "Utilidades", "Herramientas de sistema", "🧰");
        AddCatalog("Open-Shell", "Open-Shell.Open-Shell-Menu", "Utilidades", "Menú Inicio clásico", "🪟");
        AddCatalog("CCleaner", "Piriform.CCleaner", "Utilidades", "Limpieza del sistema", "🧹");
        AddCatalog("PowerToys", "Microsoft.PowerToys", "Utilidades", "Utilidades avanzadas de Microsoft", "🧰");
        AddCatalog("Notepad++", "Notepad++.Notepad++", "Utilidades", "Editor de texto avanzado", "📝");
        AddCatalog("7-Zip", "7zip.7zip", "Compresión", "Compresión y descompresión de archivos", "🗜️");
        AddCatalog("PeaZip", "Giorgiotani.Peazip", "Compresión", "Compresor de archivos", "🗜️");
        AddCatalog("WinRAR", "RARLab.WinRAR", "Compresión", "Compresor de archivos", "🗜️");
        AddCatalog("VC++ 2015-2022 x64", "Microsoft.VCRedist.2015+.x64", "VC++ Redistributables", "Runtime Visual C++ x64", "🧩");
        AddCatalog("VC++ 2015-2022 x86", "Microsoft.VCRedist.2015+.x86", "VC++ Redistributables", "Runtime Visual C++ x86", "🧩");
        AddCatalog("VC++ 2015-2022 ARM64", "Microsoft.VCRedist.2015+.arm64", "VC++ Redistributables", "Runtime Visual C++ ARM64", "🧩");
        AddCatalog("VC++ 2013 x64", "Microsoft.VCRedist.2013.x64", "VC++ Redistributables", "Runtime Visual C++ 2013 x64", "🧩");
        AddCatalog("VC++ 2013 x86", "Microsoft.VCRedist.2013.x86", "VC++ Redistributables", "Runtime Visual C++ 2013 x86", "🧩");
        AddCatalog("VC++ 2012 x64", "Microsoft.VCRedist.2012.x64", "VC++ Redistributables", "Runtime Visual C++ 2012 x64", "🧩");
        AddCatalog("VC++ 2012 x86", "Microsoft.VCRedist.2012.x86", "VC++ Redistributables", "Runtime Visual C++ 2012 x86", "🧩");
        AddCatalog("VC++ 2010 x64", "Microsoft.VCRedist.2010.x64", "VC++ Redistributables", "Runtime Visual C++ 2010 x64", "🧩");
        AddCatalog("VC++ 2010 x86", "Microsoft.VCRedist.2010.x86", "VC++ Redistributables", "Runtime Visual C++ 2010 x86", "🧩");
        AddCatalog("Python 3.14 x64", "Python.Python.3.14", "Desarrollo", "Lenguaje Python 3.14", "🐍");
        AddCatalog("Git", "Git.Git", "Desarrollo", "Sistema de control de versiones", "🌿");
        AddCatalog("FileZilla", "TimKosse.FileZilla.Client", "Desarrollo", "Cliente FTP/SFTP", "📁");
        AddCatalog("WinSCP", "WinSCP.WinSCP", "Desarrollo", "Cliente SFTP/SCP/FTP", "📁");
        AddCatalog("PuTTY", "PuTTY.PuTTY", "Redes", "Cliente SSH y Telnet", "🖥️");
        AddCatalog("WinMerge", "WinMerge.WinMerge", "Desarrollo", "Comparar y fusionar archivos", "🔀");
        AddCatalog("Eclipse IDE", "EclipseFoundation.EclipseIDE", "Desarrollo", "IDE para Java", "💻");
        AddCatalog("Visual Studio Code", "Microsoft.VisualStudioCode", "Desarrollo", "Editor de código de Microsoft", "💻");
        AddCatalog("Cursor", "Anysphere.Cursor", "Desarrollo", "Editor de código con IA", "💻");
        AddCatalog("Wireshark", "WiresharkFoundation.Wireshark", "Redes", "Analizador de protocolos de red", "🦈");
        AddCatalog("Rufus", "Rufus.Rufus", "Sistemas", "Creación de USB arrancables", "💾");
        AddCatalog("Ventoy", "Ventoy.Ventoy", "Sistemas", "USB multiboot para imágenes ISO", "🔌");
        AddCatalog("Files", "FilesCommunity.Files", "Utilidades", "Explorador de archivos moderno para Windows", "📁");
        AddCatalog("LocalSend", "LocalSend.LocalSend", "Utilidades", "Transferencia local de archivos entre dispositivos", "📤");
        AddCatalog("Ditto", "Ditto.Ditto", "Utilidades", "Gestor avanzado del portapapeles", "📋");
        AddCatalog("Bitwarden", "Bitwarden.Bitwarden", "Seguridad", "Gestor de contraseñas", "🔐");
        AddCatalog("CrystalDiskInfo", "CrystalDewWorld.CrystalDiskInfo", "Sistema", "Información y salud SMART de discos", "💽");
        AddCatalog("FxSound", "fxsound.fxsound", "Multimedia", "Mejora y ecualización de audio", "🔊");
        foreach (var item in Catalog) item.PropertyChanged += SoftwareItem_PropertyChanged;
        CategoryComboBox.Items.Add("Todas");
        foreach (var category in Catalog.Select(x => x.Category).Distinct().OrderBy(x => x)) CategoryComboBox.Items.Add(category);
        CategoryComboBox.SelectedIndex = 0;
    }
    private void AddCatalog(string name, string id, string category, string description, string icon)
        => Catalog.Add(new SoftwareItem { Name = name, Id = id, Category = category, Description = description, Icon = icon, Status = "Comprobando…" });

    private void ApplySettingsToUi()
    {
        SilentCheckBox.IsChecked = _settings.SilentUpdates;
        InstallSilentCheckBox.IsChecked = _settings.SilentInstalls;
        SettingsSilentUpdates.IsChecked = _settings.SilentUpdates;
        SettingsSilentInstalls.IsChecked = _settings.SilentInstalls;
        SettingsCheckUpdatesOnStartup.IsChecked = _settings.CheckUpdatesOnStartup;
        SettingsIncludeUnknown.IsChecked = _settings.IncludeUnknown;
        SettingsIncludePinned.IsChecked = _settings.IncludePinned;
        SettingsEnableNotifications.IsChecked = _settings.EnableNotifications;
        ApplyLightTheme();
        UpdateIgnoredText();
    }

    private async Task RefreshCatalogStatusAsync()
    {
        try
        {
            var installed = await _winget.GetInstalledIdsAsync(Catalog.Select(x => x.Id));
            foreach (var app in Catalog)
            {
                app.Status = installed.Contains(app.Id) ? (WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado") : "No instalado";
                if (app.Status is "Instalado" or "Protegido") app.IsSelected = false;
            }
            UpdateInstallCounter();
        }
        catch (Exception ex)
        {
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR catálogo: {ex}");
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshUpdatesAsync();

    private async Task RefreshUpdatesAsync()
    {
        if (_busy) return;
        SetBusy(true, "Buscando actualizaciones…");
        ProgressBar.IsIndeterminate = true;
        try
        {
            var allUpdates = await _winget.GetUpdatesAsync(_settings.IncludeUnknown, _settings.IncludePinned);
            var updates = allUpdates.Where(p =>
                !_ignoredUpdateApps.Contains(p.Id) &&
                !_ignoredUpdateVersions.Contains($"{p.Id}|{p.AvailableVersion}")).ToList();
            foreach (var old in Updates) old.PropertyChanged -= Package_PropertyChanged;
            Updates.Clear();
            foreach (var package in updates) { package.PropertyChanged += Package_PropertyChanged; Updates.Add(package); }
            SelectAllCheckBox.IsChecked = Updates.Count > 0;
            StatusText.Text = Updates.Count == 0 ? "Todo está actualizado." : $"Se han encontrado {Updates.Count} actualizaciones.";
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Búsqueda: {Updates.Count} actualizaciones.");
            if (_settings.EnableNotifications && Updates.Count > 0)
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Notificación: hay {Updates.Count} actualizaciones disponibles.");
            UpdateCounters();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Error al consultar WinGet.";
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR actualizaciones: {ex}");
            MessageBox.Show(ex.Message, "Decyber Tools", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { ProgressBar.IsIndeterminate = false; ProgressBar.Value = 0; SetBusy(false); }
    }

    private async void UpdateSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        UpdatesGrid.CommitEdit(); UpdatesGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var selected = Updates.Where(x => x.IsSelected).ToList(); if (selected.Count == 0) return;
        if (MessageBox.Show($"Se actualizarán {selected.Count} programas, uno por uno.\n\n¿Continuar?", "Confirmar actualizaciones", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        PrepareQueue(selected.Select(x => new OperationItem { Type = "Actualizar", Name = x.Name, Id = x.Id }));
        SetBusy(true, "Actualizando…"); ProgressBar.IsIndeterminate = false; ProgressBar.Maximum = selected.Count; ProgressBar.Value = 0;
        var ok = 0; var failed = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                if (!await WaitForQueueAsync()) break;
                var package = selected[i];
                var operation = Operations.FirstOrDefault(o => o.Type == "Actualizar" && o.Id.Equals(package.Id, StringComparison.OrdinalIgnoreCase) && o.Status == "En espera");
                if (operation is not null) operation.Status = "Ejecutando";
                package.Status = "Actualizando…"; StatusText.Text = $"{i + 1}/{selected.Count} · {package.Name}";
                _log.AppendLine($"\n[{DateTime.Now:HH:mm:ss}] Actualizando {package.Name} ({package.Id})…");
                var result = await _winget.UpgradeAsync(package, SilentCheckBox.IsChecked == true);
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Actualizando {package.Name} ({package.Id})…\n{result.Output}\n");
                if (result.Success)
                {
                    package.Status="Instalado"; package.IsSelected=false; ok++;
                    if(operation is not null) operation.Status="Correcto";
                    AddHistory("Actualización",package.Name,package.Id,"Correcto",$"{package.InstalledVersion} → {package.AvailableVersion}");
                }
                else if (WingetService.RequiresInstallerMigration(result.Output))
                {
                    package.Status="Requiere migración"; if(operation is not null)operation.Status="Requiere migración";
                    if(MessageBox.Show($"{package.Name} usa ahora una tecnología de instalación diferente. Para actualizar hay que desinstalar la versión actual e instalar la nueva.\n\n¿Realizar la migración?","Migración de paquete",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)
                    {
                        var migration=await _winget.MigratePackageAsync(package.Id,SilentCheckBox.IsChecked==true);
                        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Migración {package.Name}: {migration.Output}");
                        if(migration.Success){package.Status="Instalado";package.IsSelected=false;ok++;if(operation is not null)operation.Status="Correcto";AddHistory("Migración",package.Name,package.Id,"Correcto",migration.Output);}
                        else
                        {
                            var stillInstalled=await _winget.IsInstalledAsync(package.Id);
                            package.Status = WingetService.ProprietaryUninstallerFailed(migration.Output)
                                ? "Requiere desinstalación manual"
                                : (stillInstalled ? "Instalado · migración pendiente" : "Error");
                            failed++;
                            if(operation is not null) operation.Status = WingetService.ProprietaryUninstallerFailed(migration.Output) ? "Intervención manual" : "Error";
                            AddHistory("Migración",package.Name,package.Id,"Error",ShortDetails(migration.Output));
                        }
                    }
                    else { package.Status="Migración pendiente"; failed++; if(operation is not null)operation.Status="Omitido"; }
                }
                else if (WingetService.WasUacCancelled(result.Output))
                {
                    package.Status="Cancelado"; failed++; if(operation is not null)operation.Status="Cancelado";
                    AddHistory("Actualización",package.Name,package.Id,"Cancelado","Operación cancelada por el usuario.");
                }
                else if (WingetService.UpgradeFailedDuringUninstall(result.Output))
                {
                    package.Status="Requiere reparación";
                    if(operation is not null) operation.Status="Requiere reparación";

                    var retry = MessageBox.Show(
                        $"{package.Name} no pudo retirar la versión anterior (1603).\n\n" +
                        "Podemos intentar desinstalarla con el contexto correcto y, si funciona, instalar la nueva versión.\n\n" +
                        "¿Quieres intentarlo?",
                        "Recuperar actualización",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (retry == MessageBoxResult.Yes)
                    {
                        var repair = await _winget.MigratePackageAsync(package.Id, SilentCheckBox.IsChecked == true);
                        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Recuperación {package.Name}: {repair.Output}");

                        if (repair.Success)
                        {
                            package.Status="Instalado";
                            package.IsSelected=false;
                            ok++;
                            if(operation is not null) operation.Status="Correcto";
                            AddHistory("Recuperación",package.Name,package.Id,"Correcto",repair.Output);
                        }
                        else
                        {
                            var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                            package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                            failed++;
                            if(operation is not null) operation.Status="Error";
                            AddHistory("Recuperación",package.Name,package.Id,"Error",ShortDetails(repair.Output));
                        }
                    }
                    else
                    {
                        var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                        package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                        failed++;
                        if(operation is not null) operation.Status="Omitido";
                    }
                }
                else if (WingetService.ProprietaryUninstallerFailed(result.Output))
                {
                    var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                    package.Status = stillInstalled ? "Requiere desinstalación manual" : "Error";
                    failed++;
                    if(operation is not null) operation.Status="Intervención manual";
                    AddHistory("Actualización",package.Name,package.Id,"Intervención manual",
                        "El desinstalador propio devolvió 0xFFFFFFFF. No se forzó la retirada automática.");
                }
                else
                {
                    var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                    package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                    failed++;
                    if(operation is not null) operation.Status="Error";
                    AddHistory("Actualización",package.Name,package.Id,"Error",ShortDetails(result.Output));
                }
                ProgressBar.Value = i + 1;
            }
            StatusText.Text = failed == 0 ? $"Actualización terminada: {ok} correctas." : $"Actualización terminada: {ok} correctas y {failed} con error.";
        }
        finally { SetBusy(false); UpdateCounters(); _installedLoaded = false; }
    }

    private async void InstallSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        CatalogGrid.CommitEdit(); SearchResultsGrid.CommitEdit();
        var selected = Catalog.Where(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido")).Concat(SearchResults.Where(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido"))).GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        if (selected.Count == 0) return;
        if (MessageBox.Show($"Se instalarán {selected.Count} aplicaciones mediante WinGet.\n\n¿Continuar?", "Confirmar instalación", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        PrepareQueue(selected.Select(x => new OperationItem { Type = "Instalar", Name = x.Name, Id = x.Id }));
        SetBusy(true, "Instalando aplicaciones…"); ProgressBar.IsIndeterminate = false; ProgressBar.Maximum = selected.Count; ProgressBar.Value = 0;
        var ok = 0; var failed = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                if (!await WaitForQueueAsync()) break;
                var app = selected[i];
                var operation = Operations.FirstOrDefault(o => o.Type == "Instalar" && o.Id.Equals(app.Id, StringComparison.OrdinalIgnoreCase) && o.Status == "En espera");
                if (operation is not null) operation.Status = "Ejecutando";
                StatusText.Text = $"{i + 1}/{selected.Count} · Comprobando {app.Name}";
                if (await _winget.IsInstalledAsync(app.Id))
                {
                    app.Status = WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado"; app.IsSelected = false; ok++;
                    if (operation is not null) operation.Status = "Omitido";
                    AddHistory("Instalación", app.Name, app.Id, "Omitido", "Ya estaba instalado; no se ha reinstalado.");
                    _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {app.Name} ya estaba instalado; instalación omitida.");
                }
                else
                {
                    app.Status = "Instalando…";
                    var result = await _winget.InstallAsync(app.Id, InstallSilentCheckBox.IsChecked == true); _log.AppendLine(result.Output);
                    if (result.Success) { app.Status = "Instalado"; app.IsSelected = false; ok++; if (operation is not null) operation.Status = "Correcto"; AddHistory("Instalación", app.Name, app.Id, "Correcto", app.Version); }
                    else { app.Status = "Error"; failed++; if (operation is not null) operation.Status = "Error"; AddHistory("Instalación", app.Name, app.Id, "Error", ShortDetails(result.Output)); }
                }
                ProgressBar.Value = i + 1;
            }
            StatusText.Text = failed == 0 ? $"Instalación terminada: {ok} aplicaciones instaladas." : $"Instalación terminada: {ok} correctas y {failed} con error.";
        }
        finally { SetBusy(false); UpdateInstallCounter(); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
    }

    private async void RefreshCatalogButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return; SetBusy(true, "Actualizando estado del catálogo…"); ProgressBar.IsIndeterminate = true;
        try { await RefreshCatalogStatusAsync(); StatusText.Text = "Estados del catálogo actualizados."; }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private void BasicProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile("Google.Chrome", "7zip.7zip", "VideoLAN.VLC", "voidtools.Everything", "Microsoft.PowerToys");
    private void TechProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile("7zip.7zip", "Notepad++.Notepad++", "Microsoft.PowerToys", "Git.Git", "Microsoft.VisualStudioCode", "PuTTY.PuTTY", "WinSCP.WinSCP", "Rufus.Rufus", "Ventoy.Ventoy");
    private void NetworkProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile("PuTTY.PuTTY", "WinSCP.WinSCP", "WiresharkFoundation.Wireshark", "Microsoft.PowerToys");
    private void MediaProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile("VideoLAN.VLC", "OBSProject.OBSStudio", "Spotify.Spotify", "Discord.Discord", "Telegram.TelegramDesktop");
    private void ClearProfileButton_Click(object sender, RoutedEventArgs e) { foreach (var item in Catalog) item.IsSelected = false; foreach (var item in SearchResults) item.IsSelected = false; StatusText.Text = "Selección vaciada."; UpdateInstallCounter(); }
    private void ApplyProfile(params string[] ids) { var wanted = ids.ToHashSet(StringComparer.OrdinalIgnoreCase); foreach (var item in Catalog) item.IsSelected = item.Status != "Instalado" && item.Status != "Protegido" && wanted.Contains(item.Id); StatusText.Text = $"Perfil aplicado: {Catalog.Count(x => x.IsSelected)} aplicaciones seleccionadas."; UpdateInstallCounter(); }

    private async void WingetSearchButton_Click(object sender, RoutedEventArgs e) => await SearchWingetAsync();
    private async void WingetSearchTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await SearchWingetAsync(); } }
    private async Task SearchWingetAsync()
    {
        if (_busy) return; var query = WingetSearchTextBox.Text.Trim(); if (query.Length < 2) { StatusText.Text = "Escribe al menos 2 caracteres para buscar en WinGet."; return; }
        SetBusy(true, $"Buscando '{query}' en WinGet…"); ProgressBar.IsIndeterminate = true;
        try
        {
            SearchResults.Clear(); var results = await _winget.SearchAsync(query); var installed = await _winget.GetInstalledIdsAsync(results.Select(x => x.Id));
            foreach (var item in results) { item.Status = installed.Contains(item.Id) ? (WingetService.IsProtectedPackage(item.Id) ? "Protegido" : "Instalado") : "Disponible"; item.PropertyChanged += SoftwareItem_PropertyChanged; SearchResults.Add(item); }
            SearchResultsPanel.Visibility = SearchResults.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = $"{SearchResults.Count} resultados para '{query}'.";
        }
        catch (Exception ex) { _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR búsqueda: {ex}"); MessageBox.Show(ex.Message, "Búsqueda WinGet", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); UpdateInstallCounter(); }
    }

    private async Task RefreshInstalledAsync()
    {
        if (_busy) return; SetBusy(true, "Leyendo aplicaciones instaladas…"); ProgressBar.IsIndeterminate = true;
        try
        {
            foreach (var old in InstalledPackages) old.PropertyChanged -= InstalledPackage_PropertyChanged;
            InstalledPackages.Clear();
            foreach (var app in await _winget.GetInstalledPackagesAsync()) { app.Status = WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado"; app.PropertyChanged += InstalledPackage_PropertyChanged; InstalledPackages.Add(app); }
            _installedLoaded = true; InstalledCountText.Text = $"{InstalledPackages.Count} aplicaciones detectadas por WinGet."; InstalledView.Refresh(); StatusText.Text = "Lista de aplicaciones instaladas actualizada."; UpdateUninstallCounter();
        }
        catch (Exception ex) { _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR instaladas: {ex}"); MessageBox.Show(ex.Message, "Aplicaciones instaladas", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void RefreshInstalledButton_Click(object sender, RoutedEventArgs e) => await RefreshInstalledAsync();

    private async void UninstallSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return; InstalledGrid.CommitEdit();
        var selected = InstalledPackages.Where(x => x.IsSelected).ToList(); if (selected.Count == 0) return;
        if (MessageBox.Show($"Se desinstalarán {selected.Count} aplicaciones.\n\nEsta acción puede eliminar datos o configuraciones de esas aplicaciones. ¿Continuar?", "Confirmar desinstalación", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        SetBusy(true, "Desinstalando…"); ProgressBar.IsIndeterminate = false; ProgressBar.Maximum = selected.Count; ProgressBar.Value = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                var app = selected[i]; StatusText.Text = $"{i + 1}/{selected.Count} · {app.Name}";
                if (WingetService.IsProtectedPackage(app.Id))
                {
                    _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {app.Name}: componente protegido; desinstalación omitida.");
                    AddHistory("Desinstalación", app.Name, app.Id, "Omitido", "Componente protegido de Windows");
                    app.IsSelected = false; ProgressBar.Value = i + 1; continue;
                }
                var result = await _winget.UninstallAsync(app.Id, true); _log.AppendLine(result.Output);
                var stillInstalled = !result.Success && await _winget.IsInstalledAsync(app.Id);
                AddHistory("Desinstalación", app.Name, app.Id, result.Success ? "Correcto" : "Error", result.Success ? app.Version : ShortDetails(result.Output) + (stillInstalled ? " · Sigue instalado" : ""));
                ProgressBar.Value = i + 1;
            }
            _installedLoaded = false;
        }
        finally { SetBusy(false); }
        await RefreshInstalledAsync();
        await RefreshCatalogStatusAsync();
    }

    private void UpdatesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || ClickCameFromCheckBox(e.OriginalSource)) return;
        if (GetRowItem<PackageUpdate>(e) is { } item) item.IsSelected = !item.IsSelected;
    }

    private void CatalogGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || ClickCameFromCheckBox(e.OriginalSource)) return;
        if (GetRowItem<SoftwareItem>(e) is { } item && item.Status != "Instalado" && item.Status != "Protegido")
            item.IsSelected = !item.IsSelected;
    }

    private void SearchResultsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || ClickCameFromCheckBox(e.OriginalSource)) return;
        if (GetRowItem<SoftwareItem>(e) is { } item && item.Status != "Instalado" && item.Status != "Protegido")
            item.IsSelected = !item.IsSelected;
    }

    private void InstalledGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || ClickCameFromCheckBox(e.OriginalSource)) return;
        if (GetRowItem<InstalledPackage>(e) is { } item) item.IsSelected = !item.IsSelected;
    }

    private void TweakGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_busy || ClickCameFromCheckBox(e.OriginalSource)) return;
        if (GetRowItem<TweakOption>(e) is { } item) item.IsSelected = !item.IsSelected;
    }

    private static T? GetRowItem<T>(MouseButtonEventArgs e) where T : class
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        return row?.Item as T;
    }

    private static bool ClickCameFromCheckBox(object source)
    {
        var current = source as DependencyObject;
        while (current is not null)
        {
            if (current is CheckBox) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void CatalogGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is SoftwareItem item)
        {
            CatalogGrid.SelectedItem = item;
            row.IsSelected = true;
            _contextCatalogItem = item;
        }
    }

    private async void ContextInstall_Click(object sender, RoutedEventArgs e)
    {
        var item = _contextCatalogItem ?? CatalogGrid.SelectedItem as SoftwareItem;
        if (item is null || _busy) return;
        if (await _winget.IsInstalledAsync(item.Id))
        {
            item.Status = WingetService.IsProtectedPackage(item.Id) ? "Protegido" : "Instalado";
            item.IsSelected = false;
            StatusText.Text = $"{item.Name} ya está instalado.";
            return;
        }
        if (MessageBox.Show($"¿Instalar {item.Name} mediante WinGet?", "Instalar aplicación", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SetBusy(true, $"Instalando {item.Name}…"); ProgressBar.IsIndeterminate = true;
        try
        {
            item.Status = "Instalando…";
            var result = await _winget.InstallAsync(item.Id, InstallSilentCheckBox.IsChecked == true);
            _log.AppendLine(result.Output);
            item.Status = result.Success ? "Instalado" : "Error";
            AddHistory("Instalación", item.Name, item.Id, result.Success ? "Correcto" : "Error", result.Success ? item.Version : ShortDetails(result.Output));
            StatusText.Text = result.Success ? $"{item.Name} instalado correctamente." : $"Error al instalar {item.Name}.";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
    }

    private async void ContextUninstall_Click(object sender, RoutedEventArgs e)
    {
        var item = _contextCatalogItem ?? CatalogGrid.SelectedItem as SoftwareItem;
        if (item is null || _busy) return;
        if (!await _winget.IsInstalledAsync(item.Id))
        {
            item.Status = "No instalado";
            StatusText.Text = $"{item.Name} no está instalado.";
            return;
        }
        if (WingetService.IsProtectedPackage(item.Id))
        {
            item.Status = "Protegido";
            MessageBox.Show($"{item.Name} es un componente protegido de Windows y no se desinstalará desde esta aplicación.", "Componente protegido", MessageBoxButton.OK, MessageBoxImage.Information);
            StatusText.Text = $"{item.Name}: componente protegido.";
            return;
        }
        if (MessageBox.Show($"¿Desinstalar {item.Name}?\n\nWindows solicitará permisos de administrador si son necesarios.", "Desinstalar aplicación", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        SetBusy(true, $"Desinstalando {item.Name}…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var result = await _winget.UninstallAsync(item.Id, true);
            _log.AppendLine(result.Output);
            AddHistory("Desinstalación", item.Name, item.Id, result.Success ? "Correcto" : "Error", result.Success ? "Desde menú contextual" : ShortDetails(result.Output));
            var stillInstalled = !result.Success && await _winget.IsInstalledAsync(item.Id);
            item.Status = result.Success ? "No instalado" : (stillInstalled ? "Instalado" : item.Status);
            StatusText.Text = result.Success ? $"{item.Name} desinstalado correctamente." : $"No se pudo desinstalar {item.Name}. {(stillInstalled ? "La aplicación sigue instalada." : "")}";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
    }

    private void UpdatesGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is PackageUpdate item)
        {
            UpdatesGrid.SelectedItem = item;
            row.IsSelected = true;
            _contextUpdateItem = item;
        }
    }

    private async void UpdateDetails_Click(object sender, RoutedEventArgs e)
    {
        var item = _contextUpdateItem ?? UpdatesGrid.SelectedItem as PackageUpdate;
        if (item is null) return;
        var details = await _winget.ShowPackageAsync(item.Id);
        var window = new Window
        {
            Title = $"Detalles - {item.Name}", Width = 800, Height = 600, Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new TextBox { Text = details, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"), Padding = new Thickness(12) }
        };
        window.ShowDialog();
    }

    private void IgnoreUpdateVersion_Click(object sender, RoutedEventArgs e)
    {
        var item = _contextUpdateItem ?? UpdatesGrid.SelectedItem as PackageUpdate;
        if (item is null) return;
        _ignoredUpdateVersions.Add($"{item.Id}|{item.AvailableVersion}");
        _storage.SaveIgnoredUpdateVersions(_ignoredUpdateVersions);
        Updates.Remove(item);
        UpdateIgnoredText(); UpdateCounters();
        StatusText.Text = $"Se ignorará {item.Name} {item.AvailableVersion}. Futuras versiones volverán a aparecer.";
    }

    private void IgnoreUpdateApp_Click(object sender, RoutedEventArgs e)
    {
        var item = _contextUpdateItem ?? UpdatesGrid.SelectedItem as PackageUpdate;
        if (item is null) return;
        _ignoredUpdateApps.Add(item.Id);
        _storage.SaveIgnoredUpdateApps(_ignoredUpdateApps);
        Updates.Remove(item);
        UpdateIgnoredText(); UpdateCounters();
        StatusText.Text = $"Se ignorarán las actualizaciones de {item.Name}.";
    }

    private void ClearIgnoredUpdates_Click(object sender, RoutedEventArgs e)
    {
        _ignoredUpdateApps.Clear(); _ignoredUpdateVersions.Clear();
        _storage.SaveIgnoredUpdateApps(_ignoredUpdateApps);
        _storage.SaveIgnoredUpdateVersions(_ignoredUpdateVersions);
        UpdateIgnoredText();
        StatusText.Text = "Lista de actualizaciones ignoradas borrada.";
    }

    private void UpdateIgnoredText()
    {
        if (IgnoredUpdatesText is null) return;
        IgnoredUpdatesText.Text = $"{_ignoredUpdateApps.Count} aplicaciones · {_ignoredUpdateVersions.Count} versiones ignoradas";
    }

    private void PrepareQueue(IEnumerable<OperationItem> items)
    {
        foreach (var old in Operations.Where(o => o.Status == "En espera").ToList()) old.Status = "Cancelado";
        foreach (var item in items) Operations.Add(item);
        _queueCancelled = false;
        _queuePaused = false;
        if (PauseQueueButton is not null) PauseQueueButton.Content = "Pausar cola";
        UpdateQueueStatus();
    }

    private async Task<bool> WaitForQueueAsync()
    {
        while (_queuePaused && !_queueCancelled)
        {
            UpdateQueueStatus();
            await Task.Delay(200);
        }
        if (_queueCancelled)
        {
            foreach (var op in Operations.Where(o => o.Status == "En espera")) op.Status = "Cancelado";
            UpdateQueueStatus();
            return false;
        }
        return true;
    }

    private void PauseQueueButton_Click(object sender, RoutedEventArgs e)
    {
        _queuePaused = !_queuePaused;
        PauseQueueButton.Content = _queuePaused ? "Reanudar cola" : "Pausar cola";
        UpdateQueueStatus();
    }

    private void CancelQueueButton_Click(object sender, RoutedEventArgs e)
    {
        _queueCancelled = true;
        foreach (var op in Operations.Where(o => o.Status == "En espera")) op.Status = "Cancelado";
        UpdateQueueStatus();
        StatusText.Text = "Se cancelarán las operaciones pendientes. La operación actual no se interrumpe.";
    }

    private void ClearQueueButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var op in Operations.Where(o => o.Status != "Ejecutando" && o.Status != "En espera").ToList()) Operations.Remove(op);
        UpdateQueueStatus();
    }

    private void UpdateQueueStatus()
    {
        if (QueueStatusText is null) return;
        var waiting = Operations.Count(o => o.Status == "En espera");
        var running = Operations.Count(o => o.Status == "Ejecutando");
        QueueStatusText.Text = _queuePaused ? $"Pausada · {waiting} pendientes" : running > 0 ? $"{running} ejecutando · {waiting} pendientes" : waiting > 0 ? $"{waiting} pendientes" : "Sin operaciones pendientes";
    }

    private void ApplyLightTheme()
    {
        SetBrush("AppBg", "#F6F8FB");
        SetBrush("Panel", "#FFFFFF");
        SetBrush("AltRow", "#FFFFFF");
        SetBrush("HeaderBg", "#F4F6F9");
        SetBrush("InputBg", "#FFFFFF");
        SetBrush("TextMain", "#182230");
        SetBrush("TextMuted", "#667085");
        SetBrush("Line", "#E3E7ED");
        Background = (Brush)FindResource("AppBg");
        Foreground = (Brush)FindResource("TextMain");
    }

    private void SetBrush(string key, string color)
    {
        var parsed = (Color)ColorConverter.ConvertFromString(color);
        // Los SolidColorBrush cargados desde XAML pueden quedar congelados (Freezable).
        // No modificamos la instancia existente: sustituimos el recurso completo.
        Resources[key] = new SolidColorBrush(parsed);
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T typed) return typed;
            child = VisualTreeHelper.GetParent(child);
        }
        return null;
    }

    private void InstalledFilterTextBox_TextChanged(object sender, TextChangedEventArgs e) => InstalledView?.Refresh();
    private bool FilterInstalled(object obj)
    {
        if (obj is not InstalledPackage item) return false; var text = InstalledFilterTextBox?.Text?.Trim() ?? "";
        return text.Length == 0 || item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Id.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _busy || MainTabs.SelectedIndex != 3 || _installedLoaded) return;
        await RefreshInstalledAsync();
    }

    private void AddHistory(string action, string name, string id, string result, string details)
    {
        History.Insert(0, new HistoryEntry { Date = DateTime.Now, Action = action, Name = name, Id = id, Result = result, Details = details });
        _storage.SaveHistory(History);
    }

    private static string ShortDetails(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Sin detalles";
        var line = value.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "Error";
        return line.Length > 160 ? line[..160] + "…" : line;
    }


    private bool FilterTweaks(object item)
    {
        if (item is not TweakOption tweak) return false;
        var category = TweakCategoryComboBox?.SelectedItem?.ToString() ?? "Todas";
        var search = TweakSearchTextBox?.Text?.Trim() ?? "";
        if (category != "Todas" && !tweak.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) return false;
        var risk = (TweakRiskComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Todos";
        var status = (TweakStatusComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Todos";
        if (risk != "Todos" && !tweak.Risk.Equals(risk, StringComparison.OrdinalIgnoreCase)) return false;
        if (status != "Todos" && !tweak.Status.Equals(status, StringComparison.OrdinalIgnoreCase)) return false;
        if (TweakFavoritesOnlyCheckBox?.IsChecked == true && !tweak.IsFavorite) return false;
        return search.Length == 0 || tweak.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || tweak.Description.Contains(search, StringComparison.OrdinalIgnoreCase) || tweak.Id.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshTweaksUi()
    {
        _tweaks.Refresh(TweakOptions);
        if (TweakCategoryComboBox is not null && TweakCategoryComboBox.Items.Count == 0)
        {
            TweakCategoryComboBox.Items.Add("Todas");
            foreach (var c in TweakOptions.Select(x => x.Category).Distinct().OrderBy(x => x)) TweakCategoryComboBox.Items.Add(c);
            TweakCategoryComboBox.SelectedIndex = 0;
        }
        var applied = TweakOptions.Count(x => x.Status == "Aplicado");
        var pending = TweakOptions.Count - applied;
        var restart = TweakOptions.Count(x => x.RequiresRestart);
        var advanced = TweakOptions.Count(x => x.Risk == "Avanzado");
        if (TweakSummaryText is not null) TweakSummaryText.Text = $"{applied} aplicados · {TweakOptions.Count} ajustes disponibles";
        if (TweakTotalCountText is not null) TweakTotalCountText.Text = TweakOptions.Count.ToString();
        if (TweakAppliedCountText is not null) TweakAppliedCountText.Text = applied.ToString();
        if (TweakPendingCountText is not null) TweakPendingCountText.Text = pending.ToString();
        if (TweakRestartCountText is not null) TweakRestartCountText.Text = restart.ToString();
        if (TweakAdvancedCountText is not null) TweakAdvancedCountText.Text = advanced.ToString();
        TweakView.Refresh();
    }

    private void TweakCategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => TweakView?.Refresh();
    private void TweakSearchTextBox_TextChanged(object sender, TextChangedEventArgs e) => TweakView?.Refresh();
    private void TweakFilter_Changed(object sender, RoutedEventArgs e) => TweakView?.Refresh();
    private void TweakFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => TweakView?.Refresh();

    private void TweakOption_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TweakOption.IsFavorite)) return;
        _storage.SaveTweakFavorites(TweakOptions.Where(x => x.IsFavorite).Select(x => x.Id));
        TweakView?.Refresh();
    }

    private void TweakExportButton_Click(object sender, RoutedEventArgs e)
    {
        var ids = TweakOptions.Where(x => x.IsSelected).Select(x => x.Id).ToList();
        if (ids.Count == 0) { StatusText.Text = "Selecciona tweaks antes de exportar un perfil."; return; }
        var dlg = new SaveFileDialog { Filter = "Perfil Decyber Tools (*.json)|*.json", FileName = "perfil-tweaks.json" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(ids, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = $"Perfil exportado: {ids.Count} tweaks.";
    }

    private void TweakImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Perfil Decyber Tools (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var ids = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(dlg.FileName)) ?? [];
            var set = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
            foreach (var t in TweakOptions) t.IsSelected = set.Contains(t.Id);
            StatusText.Text = $"Perfil importado: {TweakOptions.Count(x => x.IsSelected)} tweaks seleccionados.";
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo importar el perfil.\n\n" + ex.Message, "Importar perfil", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    private void TweakRefreshButton_Click(object sender, RoutedEventArgs e) { RefreshTweaksUi(); StatusText.Text = "Estado de tweaks actualizado."; }

    private void TweakRecommendedButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var t in TweakOptions) t.IsSelected = t.Risk == "Recomendado" && t.Status == "Sin aplicar";
        StatusText.Text = $"Preset recomendado: {TweakOptions.Count(x => x.IsSelected)} ajustes seleccionados.";
    }
    private void TweakMinimalButton_Click(object sender, RoutedEventArgs e)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "privacy-tailored", "privacy-adid", "privacy-apptrack", "ads-silent", "ads-general", "explorer-extensions", "explorer-thispc", "taskbar-endtask" };
        foreach (var t in TweakOptions) t.IsSelected = ids.Contains(t.Id) && t.Status == "Sin aplicar";
        StatusText.Text = $"Preset mínimo: {TweakOptions.Count(x => x.IsSelected)} ajustes seleccionados.";
    }
    private void TweakAdvancedButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var t in TweakOptions) t.IsSelected = t.Risk != "Avanzado" ? t.Status == "Sin aplicar" : false;
        StatusText.Text = $"Preset avanzado seguro: {TweakOptions.Count(x => x.IsSelected)} ajustes seleccionados. Los ajustes marcados como Avanzado se excluyen deliberadamente.";
    }
    private void TweakClearButton_Click(object sender, RoutedEventArgs e) { foreach (var t in TweakOptions) t.IsSelected = false; StatusText.Text = "Selección de tweaks vaciada."; }

    private async void TweakApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var unsupportedSelected = TweakOptions.Where(x => x.IsSelected && x.Status != "Sin aplicar").ToList();
        foreach (var item in unsupportedSelected) item.IsSelected = false;
        var selected = TweakOptions.Where(x => x.IsSelected && x.Status == "Sin aplicar").ToList();
        if (selected.Count == 0) { StatusText.Text = unsupportedSelected.Count > 0 ? "Los ajustes seleccionados no son aplicables en este sistema." : "Selecciona al menos un tweak."; return; }
        if (MessageBox.Show($"Se aplicarán {selected.Count} ajustes de Windows.\n\nLos valores originales se guardarán para poder restaurarlos. ¿Continuar?", "Aplicar tweaks", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SetBusy(true, "Aplicando tweaks…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _tweaks.ApplyAsync(selected);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Tweaks: {r.Ok} correctos, {r.Failed} con error. {r.Details}");
            AddHistory("Tweaks", "Ajustes de Windows", "tweaks", r.Failed == 0 ? "Correcto" : "Parcial", $"{r.Ok} aplicados; {r.Failed} errores");
            RefreshTweaksUi();
            StatusText.Text = r.Failed == 0 ? $"{r.Ok} ajustes aplicados." : $"{r.Ok} aplicados y {r.Failed} con error. Consulta el registro.";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void TweakUndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = TweakOptions.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) { StatusText.Text = "Selecciona los tweaks que quieras restaurar."; return; }
        if (MessageBox.Show($"Se intentarán restaurar los valores originales de {selected.Count} ajustes seleccionados.", "Restaurar tweaks", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        SetBusy(true, "Restaurando tweaks…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _tweaks.RestoreAsync(selected);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Restaurar tweaks: {r.Ok} correctos, {r.Failed} con error. {r.Details}");
            RefreshTweaksUi();
            StatusText.Text = r.Failed == 0 ? $"{r.Ok} ajustes restaurados." : $"{r.Ok} restaurados y {r.Failed} sin restaurar. Consulta el registro.";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void CreateRestorePointButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetBusy(true, "Creando punto de restauración…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _tweaks.CreateRestorePointAsync();
            StatusText.Text = r.Message;
            if (!r.Success) MessageBox.Show(r.Message, "Punto de restauración", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void RepairRunButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button b || b.Tag is not string id) return;
        var action = RepairActions.FirstOrDefault(x => x.Id == id); if (action is null) return;
        if (MessageBox.Show($"Ejecutar: {action.Name}?\n\n{action.Description}", "Herramientas de reparación", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        SetBusy(true, action.Name + "…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _repairs.RunAsync(id);
            AddHistory("Reparación", action.Name, id, r.Success ? "Correcto" : "Error", r.Message);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Reparación {action.Name}: {r.Message}");
            StatusText.Text = r.Message;
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private void BuildWindowsOptimizations()
    {
        WindowsOptimizations.Clear();
        WindowsOptimizations.Add(new(){Id="classic-menu",Category="Explorador",Name="Menú contextual completo",Description="Muestra directamente el menú contextual clásico/completo al pulsar el botón derecho, evitando 'Mostrar más opciones'.",Recommended="Clásico (preferencia)",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="trim",Category="SSD / NVMe",Name="TRIM para SSD/NVMe",Description="Permite a Windows informar al SSD de bloques que ya no contienen datos útiles.",Recommended="Activado",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="power",Category="CPU / Energía",Name="Plan de energía",Description="Controla el equilibrio entre consumo, temperatura y rendimiento del procesador.",Recommended="Equilibrado",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="startup",Category="Inicio",Name="Programas de inicio",Description="Muestra los programas configurados para arrancar automáticamente con Windows.",Recommended="Revisar",Risk="Seguro"});
        _ = AnalyzeWindowsOptimizationsAsync();
    }

    private async Task AnalyzeWindowsOptimizationsAsync()
    {
        foreach(var item in WindowsOptimizations)
        {
            try
            {
                if(item.Id=="classic-menu")
                {
                    item.Current=await _improvements.GetClassicContextMenuStateAsync();
                    item.Status=item.Current.Contains("Clásico",StringComparison.OrdinalIgnoreCase)?"Aplicado":"Cambio disponible";
                }
                else if(item.Id=="trim")
                {
                    var raw=await _improvements.AnalyzeStorageAsync();
                    item.Current=raw.Contains("DisableDeleteNotify = 0",StringComparison.OrdinalIgnoreCase)?"Activado":"Revisar";
                    item.Status=item.Current=="Activado"?"Correcto":"Cambio disponible";
                }
                else if(item.Id=="power")
                {
                    var raw=await _improvements.AnalyzePowerAsync();
                    var line=raw.Replace("\r","").Split('\n').FirstOrDefault(l=>l.Contains("GUID",StringComparison.OrdinalIgnoreCase)||l.Contains("Esquema",StringComparison.OrdinalIgnoreCase));
                    item.Current=string.IsNullOrWhiteSpace(line)?"Detectado":line.Trim();
                    item.Status=item.Current.Contains("Equilibr",StringComparison.OrdinalIgnoreCase)||item.Current.Contains("Balanced",StringComparison.OrdinalIgnoreCase)?"Correcto":"Opcional";
                }
                else if(item.Id=="startup")
                {
                    var raw=await _improvements.AnalyzeStartupAsync();
                    var count=raw.Replace("\r","").Split('\n').Count(l=>!string.IsNullOrWhiteSpace(l));
                    item.Current=$"{Math.Max(0,count-2)} elementos aprox.";
                    item.Status="Revisar";
                }
            }
            catch(Exception ex){item.Current="Error";item.Status=ex.Message;}
        }
    }

    private void WindowsOptimizationsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if(WindowsOptimizationsGrid.SelectedItem is not WindowsOptimizationItem item)return;
        OptimizationDetailTitle.Text=item.Name;
        OptimizationDetailText.Text=$"{item.Description}\n\nValor actual: {item.Current}\nRecomendado: {item.Recommended}\nEstado: {item.Status}\nRiesgo: {item.Risk}";
        ApplyOptimizationButton.IsEnabled=item.Id!="startup";
        RestoreOptimizationButton.IsEnabled=item.Id=="classic-menu";
        RestartExplorerButton.Visibility=item.Id=="classic-menu"?Visibility.Visible:Visibility.Collapsed;
    }

    private async void ApplyOptimizationButton_Click(object sender,RoutedEventArgs e)
    {
        if(WindowsOptimizationsGrid.SelectedItem is not WindowsOptimizationItem item)return;
        if(MessageBox.Show($"Aplicar: {item.Name}?\n\n{item.Description}","Decyber Tools",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        (bool Success,string Message) r=item.Id switch{
            "classic-menu"=>await _improvements.SetClassicContextMenuAsync(true),
            "trim"=>await _improvements.ApplyAsync("trim"),
            "power"=>await _improvements.ApplyAsync("power-balanced"),
            _=>(false,"Esta mejora es informativa por ahora.")};
        StatusText.Text=r.Message;
        await AnalyzeWindowsOptimizationsAsync();
    }

    private async void RestoreOptimizationButton_Click(object sender,RoutedEventArgs e)
    {
        if(WindowsOptimizationsGrid.SelectedItem is not WindowsOptimizationItem item)return;
        if(item.Id=="classic-menu")
        {
            var r=await _improvements.SetClassicContextMenuAsync(false);
            StatusText.Text=r.Message; await AnalyzeWindowsOptimizationsAsync();
        }
    }

    private async void RestartExplorerButton_Click(object sender,RoutedEventArgs e)
    {
        var r=await _improvements.RestartExplorerAsync();
        StatusText.Text=r.Message;
    }

    private void BuildTcpSettings()
    {
        TcpSettings.Clear();
        TcpSettings.Add(new(){Id="autotuning",Name="TCP Auto-Tuning",Recommended="Normal",Risk="Seguro",Description="Ajusta dinámicamente la ventana de recepción TCP. En Windows moderno normalmente debe permanecer en Normal."});
        TcpSettings.Add(new(){Id="rss",Name="RSS",Recommended="Activado",Risk="Seguro",Description="Reparte el procesamiento de red entre varios núcleos de CPU."});
        TcpSettings.Add(new(){Id="rsc",Name="RSC",Recommended="Según adaptador/perfil",Risk="Opcional",Description="Agrupa segmentos recibidos para reducir carga de CPU. Puede favorecer throughput, pero no siempre latencia."});
        TcpSettings.Add(new(){Id="ecn",Name="ECN",Recommended="Predeterminado",Risk="Opcional",Description="Notificación explícita de congestión. Depende también de la red y del extremo remoto."});
        TcpSettings.Add(new(){Id="mtu",Name="MTU",Recommended="Detectar / 1500 habitual",Risk="Avanzado",Description="Tamaño máximo de paquete. VPN, PPPoE y otros enlaces pueden requerir otros valores."});
        TcpSettings.Add(new(){Id="dns",Name="DNS",Recommended="Según preferencia",Risk="Seguro",Description="Servidor de resolución de nombres. Es independiente de la mayoría de parámetros TCP."});
        TcpSettings.Add(new(){Id="nagle",Name="Nagle / TCPNoDelay",Recommended="Sin modificar",Risk="Avanzado",Description="No es una aceleración universal. Solo debe tocarse para casos concretos y medidos."});
    }

    private async Task AnalyzeTcpSettingsAsync()
    {
        var raw=await _improvements.AnalyzeAsync("network");
        string FindValue(params string[] terms)
        {
            foreach(var line in raw.Replace("\r","").Split('\n'))
                if(terms.Any(term=>line.Contains(term,StringComparison.OrdinalIgnoreCase)))
                { var parts=line.Split(':',2); if(parts.Length==2)return parts[1].Trim(); }
            return "No detectado";
        }
        foreach(var item in TcpSettings)
        {
            item.Current=item.Id switch {
                "autotuning"=>FindValue("Nivel de ajuste automático","Receive Window Auto-Tuning"),
                "rss"=>FindValue("Estado de escalado en lado de recepción","Receive-Side Scaling"),
                "rsc"=>FindValue("Estado de combinación de segmentos","Receive Segment Coalescing"),
                "ecn"=>FindValue("Funcionalidad ECN","ECN Capability"),
                "mtu"=>"Consultar adaptador",
                "dns"=>"Consultar adaptador",
                "nagle"=>"No configurado por Decyber Tools",
                _=>"No detectado"};
            var n=item.Current.ToLowerInvariant();
            item.Status=item.Id switch {
                "autotuning" when n.Contains("normal")=>"Correcto",
                "rss" when n.Contains("habil")||n.Contains("enabled")=>"Correcto",
                "nagle"=>"Opcional",
                "mtu"=>"Revisar",
                "dns"=>"Informativo",
                _=>"Revisar"};
        }
        TcpSettingsGrid.Items.Refresh();
        ImprovementDetails.Text=raw;
    }

    private void TcpSettingsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if(TcpSettingsGrid.SelectedItem is not TcpImprovementItem item)return;

        string[] values=item.Id switch
        {
            "autotuning"=>["Normal","Desactivado","Restringido","HighlyRestricted","Experimental"],
            "rss"=>["Activado","Desactivado"],
            "ecn"=>["Predeterminado","Activado","Desactivado"],
            "rsc"=>["Sin cambios"],
            "mtu"=>["Sin cambios"],
            "dns"=>["Sin cambios"],
            "nagle"=>["Sin cambios"],
            _=>["Sin cambios"]
        };

        if(values.Length==1)
        {
            MessageBox.Show($"{item.Name} todavía se muestra como diagnóstico/información y no se modifica automáticamente en esta versión.", "Decyber Tools", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var combo=new ComboBox{ItemsSource=values,SelectedIndex=0,MinWidth=220,Margin=new Thickness(0,8,0,12)};
        var ok=new Button{Content="Guardar cambio",MinWidth=120,IsDefault=true};
        var cancel=new Button{Content="Cancelar",MinWidth=90,IsCancel=true};
        var panel=new StackPanel{Margin=new Thickness(18)};
        panel.Children.Add(new TextBlock{Text=item.Name,FontSize=19,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text=$"Actual: {item.Current}",Margin=new Thickness(0,8,0,0)});
        panel.Children.Add(new TextBlock{Text="Nuevo valor:"});
        panel.Children.Add(combo);
        panel.Children.Add(new TextBlock{Text=item.Description,TextWrapping=TextWrapping.Wrap,Foreground=(Brush)FindResource("TextMuted")});
        panel.Children.Add(new TextBlock{Text=$"Riesgo: {item.Risk}",Margin=new Thickness(0,8,0,12)});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        buttons.Children.Add(cancel);buttons.Children.Add(ok);panel.Children.Add(buttons);
        var dialog=new Window{Title="Preparar cambio",Content=panel,Width=470,SizeToContent=SizeToContent.Height,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
        ok.Click+=(_,_)=>{dialog.DialogResult=true;dialog.Close();};
        if(dialog.ShowDialog()==true && combo.SelectedItem is string selected && selected!="Sin cambios")
        {
            item.PendingValue=selected;
            item.Status="Pendiente";
            TcpSettingsGrid.Items.Refresh();
            UpdatePendingTcpCount();
            RefreshTcpSelectionDetails(item);
        }
    }

    private void UpdatePendingTcpCount()
    {
        var count=TcpSettings.Count(i=>!string.IsNullOrWhiteSpace(i.PendingValue));
        ApplyTcpChangesButton.Content=$"Aplicar cambios ({count})";
        ApplyTcpChangesButton.IsEnabled=count>0;
    }

    private void DiscardTcpChanges_Click(object sender,RoutedEventArgs e)
    {
        foreach(var item in TcpSettings)item.PendingValue="";
        TcpSettingsGrid.Items.Refresh();
        UpdatePendingTcpCount();
        StatusText.Text="Cambios TCP/IP pendientes descartados.";
    }

    private async void ApplyTcpChanges_Click(object sender,RoutedEventArgs e)
    {
        var pending=TcpSettings.Where(i=>!string.IsNullOrWhiteSpace(i.PendingValue)).ToList();
        if(pending.Count==0)return;
        var summary=string.Join("\n",pending.Select(i=>$"• {i.Name}: {i.Current} → {i.PendingValue}"));
        if(MessageBox.Show($"Se aplicarán {pending.Count} cambios, uno a uno:\n\n{summary}\n\n¿Continuar?","Aplicar cambios TCP/IP",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;

        SetBusy(true,"Aplicando cambios TCP/IP…");
        var okCount=0;var failCount=0;
        try
        {
            foreach(var item in pending)
            {
                StatusText.Text=$"Aplicando {item.Name}…";
                var r=await _improvements.ApplyTcpSettingAsync(item.Id,item.PendingValue);
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] TCP/IP {item.Name}: {item.Current} -> {item.PendingValue}: {r.Message}");
                if(r.Success){item.Status="Aplicado";item.PendingValue="";okCount++;}
                else{item.Status="Error";failCount++;}
                TcpSettingsGrid.Items.Refresh();
            }
            await AnalyzeTcpSettingsAsync();
            StatusText.Text=$"TCP/IP: {okCount} cambios aplicados, {failCount} con error.";
        }
        finally{SetBusy(false);UpdatePendingTcpCount();}
    }

    private void TcpSettingsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if(TcpSettingsGrid.SelectedItem is not TcpImprovementItem item)return;
        RefreshTcpSelectionDetails(item);
    }

    private void RefreshTcpSelectionDetails(TcpImprovementItem item)
    {
        ImprovementDetails.Text=$"{item.Name}\n\n¿Qué hace?\n{item.Description}\n\nValor actual:\n{item.Current}\n\nValor recomendado:\n{item.Recommended}\n\nCambio pendiente:\n{(string.IsNullOrWhiteSpace(item.PendingValue) ? "Ninguno" : item.PendingValue)}\n\nEstado:\n{item.Status}\n\nRiesgo:\n{item.Risk}";
    }

    private void ImprovementCategory_Click(object sender, RoutedEventArgs e)
    {
        if(sender is not Button b || b.Tag is not string id)return;
        _improvementId=id;

        NetworkImprovementPanel.Visibility=id=="network"?Visibility.Visible:Visibility.Collapsed;
        StorageImprovementPanel.Visibility=id=="storage"?Visibility.Visible:Visibility.Collapsed;
        PowerImprovementPanel.Visibility=id=="power"?Visibility.Visible:Visibility.Collapsed;
        StartupImprovementPanel.Visibility=id=="startup"?Visibility.Visible:Visibility.Collapsed;

        (ImprovementTitle.Text,ImprovementDescription.Text)=id switch
        {
            "network"=>("Red / TCP-IP avanzado","Auto-Tuning, RSS, RSC, ECN, MTU, DNS y otros parámetros de red."),
            "storage"=>("SSD / NVMe","TRIM, discos físicos, salud, volúmenes y espacio disponible."),
            "power"=>("CPU / Energía","Plan de energía activo, planes disponibles y configuración de rendimiento."),
            "startup"=>("Inicio de Windows","Programas y comandos configurados para iniciarse automáticamente."),
            _=>("Mejoras Windows","Diagnóstico técnico de Windows.")
        };

        StatusText.Text=$"Módulo seleccionado: {ImprovementTitle.Text}";
    }

    private async void AnalyzeModuleButton_Click(object sender,RoutedEventArgs e)
    {
        if(sender is not Button b || b.Tag is not string id)return;
        SetBusy(true,"Analizando…");
        try
        {
            var details=await _improvements.AnalyzeAsync(id);
            if(id=="storage") StorageDetails.Text=details;
            else if(id=="power") PowerDetails.Text=details;
            else if(id=="startup") StartupDetails.Text=details;
            StatusText.Text="Análisis completado.";
        }
        finally{SetBusy(false);}
    }

    private async void ApplyModuleAction_Click(object sender,RoutedEventArgs e)
    {
        if(sender is not Button b || b.Tag is not string action)return;
        var desc=action switch
        {
            "trim"=>"Activar TRIM para SSD/NVMe",
            "power-balanced"=>"Cambiar al plan Equilibrado",
            "power-high"=>"Cambiar al plan Alto rendimiento",
            _=>"Aplicar cambio"
        };
        if(MessageBox.Show($"{desc}?\n\nWindows puede solicitar permisos de administrador.","Decyber Tools",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;

        var r=await _improvements.ApplyAsync(action);
        StatusText.Text=r.Message;

        if(action=="trim") StorageDetails.Text=await _improvements.AnalyzeAsync("storage");
        else if(action.StartsWith("power-",StringComparison.OrdinalIgnoreCase)) PowerDetails.Text=await _improvements.AnalyzeAsync("power");
    }

    private async void AnalyzeSelectedImprovement_Click(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrEmpty(_improvementId)){StatusText.Text="Selecciona un módulo.";return;}
        SetBusy(true,"Analizando…");
        try
        {
            if(_improvementId=="network") await AnalyzeTcpSettingsAsync();
            else ImprovementDetails.Text=await _improvements.AnalyzeAsync(_improvementId);
            StatusText.Text="Análisis completado.";
        }
        finally{SetBusy(false);}
    }

    private async void AnalyzeAllImprovements_Click(object sender,RoutedEventArgs e)
    {
        SetBusy(true,"Analizando Windows…");
        try{
            var sb=new StringBuilder();
            foreach(var id in new[]{"network","storage","power","startup"}){sb.AppendLine("===== "+id.ToUpperInvariant()+" =====");sb.AppendLine(await _improvements.AnalyzeAsync(id));sb.AppendLine();}
            ImprovementTitle.Text="Análisis general";ImprovementDescription.Text="Red, almacenamiento, CPU/energía e inicio.";ImprovementDetails.Text=sb.ToString();StatusText.Text="Análisis general completado.";
        }finally{SetBusy(false);}
    }

    private async void ImprovementProfile_Click(object sender,RoutedEventArgs e)
    {
        if(string.IsNullOrEmpty(_improvementId)){StatusText.Text="Selecciona un módulo.";return;}
        if(sender is not Button b || b.Tag is not string profile)return;
        string? action=(_improvementId,profile) switch{
            ("network","default")=>"network-default",("network","gaming")=>"network-gaming",("network","10g")=>"network-10g",("network","restore")=>"network-restore",
            ("power","default")=>"power-balanced",("power","gaming")=>"power-high",("power","10g")=>"power-high",
            ("storage","default")=>"trim", _=>null};
        if(action is null){StatusText.Text="Este perfil es informativo en el módulo seleccionado.";return;}
        if(MessageBox.Show("Se aplicará un cambio técnico y Windows puede solicitar permisos. ¿Continuar?","Mejoras Windows",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        var r=await _improvements.ApplyAsync(action);StatusText.Text=r.Message;_log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Mejoras Windows {action}: {r.Message}");
        ImprovementDetails.Text=await _improvements.AnalyzeAsync(_improvementId);
    }

    private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (History.Count == 0) return;
        if (MessageBox.Show("¿Borrar todo el historial guardado por Decyber Tools?", "Borrar historial", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        History.Clear(); _storage.ClearHistory(); StatusText.Text = "Historial borrado.";
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _settings = new AppSettings { SilentUpdates = SettingsSilentUpdates.IsChecked == true, SilentInstalls = SettingsSilentInstalls.IsChecked == true, CheckUpdatesOnStartup = SettingsCheckUpdatesOnStartup.IsChecked == true, IncludeUnknown = SettingsIncludeUnknown.IsChecked == true, IncludePinned = SettingsIncludePinned.IsChecked == true, EnableNotifications = SettingsEnableNotifications.IsChecked == true };
        _storage.SaveSettings(_settings); SilentCheckBox.IsChecked = _settings.SilentUpdates; InstallSilentCheckBox.IsChecked = _settings.SilentInstalls; ApplyLightTheme(); StatusText.Text = "Ajustes guardados.";
    }

    private void ResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _settings = new AppSettings(); ApplySettingsToUi(); _storage.SaveSettings(_settings); StatusText.Text = "Ajustes restablecidos a sus valores predeterminados.";
    }

    private bool FilterCatalog(object obj)
    {
        if (obj is not SoftwareItem item) return false; var category = CategoryComboBox?.SelectedItem?.ToString() ?? "Todas"; var text = CatalogFilterTextBox?.Text?.Trim() ?? "";
        return (category == "Todas" || item.Category == category) && (text.Length == 0 || item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Id.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Description.Contains(text, StringComparison.OrdinalIgnoreCase));
    }
    private void CatalogFilter_Changed(object sender, EventArgs e) => CatalogView?.Refresh();
    private void SelectAllCheckBox_Click(object sender, RoutedEventArgs e) { var value = SelectAllCheckBox.IsChecked == true; foreach (var item in Updates) item.IsSelected = value; UpdateCounters(); }
    private void Package_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(PackageUpdate.IsSelected)) Dispatcher.Invoke(UpdateCounters); }
    private void SoftwareItem_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(SoftwareItem.IsSelected)) Dispatcher.Invoke(UpdateInstallCounter); }
    private void InstalledPackage_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(InstalledPackage.IsSelected)) Dispatcher.Invoke(UpdateUninstallCounter); }

    private void UpdateCounters()
    {
        var selected = Updates.Count(x => x.IsSelected); CountText.Text = $"{Updates.Count} actualizaciones · {selected} seleccionadas"; UpdateSelectedButton.Content = selected == 1 ? "Actualizar seleccionada" : $"Actualizar seleccionadas ({selected})"; UpdateSelectedButton.IsEnabled = !_busy && selected > 0;
        if (Updates.Count == 0) SelectAllCheckBox.IsChecked = false; else if (selected == Updates.Count) SelectAllCheckBox.IsChecked = true; else if (selected == 0) SelectAllCheckBox.IsChecked = false; else SelectAllCheckBox.IsChecked = null;
    }
    private void UpdateInstallCounter() { var selected = Catalog.Count(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido")) + SearchResults.Count(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido")); InstallSelectedButton.Content = selected == 1 ? "Instalar seleccionada" : $"Instalar seleccionadas ({selected})"; InstallSelectedButton.IsEnabled = !_busy && selected > 0; }
    private void UpdateUninstallCounter() { var selected = InstalledPackages.Count(x => x.IsSelected); UninstallSelectedButton.Content = selected == 1 ? "Desinstalar seleccionada" : $"Desinstalar seleccionadas ({selected})"; UninstallSelectedButton.IsEnabled = !_busy && selected > 0; }

    private void SetBusy(bool busy, string? text = null)
    {
        _busy = busy;
        RefreshButton.IsEnabled = !busy; UpdatesGrid.IsEnabled = !busy; SilentCheckBox.IsEnabled = !busy; SelectAllCheckBox.IsEnabled = !busy;
        CatalogGrid.IsEnabled = !busy; SearchResultsGrid.IsEnabled = !busy; WingetSearchButton.IsEnabled = !busy; WingetSearchTextBox.IsEnabled = !busy; CategoryComboBox.IsEnabled = !busy; CatalogFilterTextBox.IsEnabled = !busy; InstallSilentCheckBox.IsEnabled = !busy;
        BasicProfileButton.IsEnabled = !busy; TechProfileButton.IsEnabled = !busy; NetworkProfileButton.IsEnabled = !busy; MediaProfileButton.IsEnabled = !busy; ClearProfileButton.IsEnabled = !busy; RefreshCatalogButton.IsEnabled = !busy;
        InstalledGrid.IsEnabled = !busy; RefreshInstalledButton.IsEnabled = !busy; InstalledFilterTextBox.IsEnabled = !busy;
        if (text is not null) StatusText.Text = text; UpdateCounters(); UpdateInstallCounter(); UpdateUninstallCounter();
    }

    private void LogButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new Window { Title = "Registro - Decyber Tools", Width = 850, Height = 560, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new TextBox { Text = _log.Length == 0 ? "Todavía no hay entradas en el registro." : _log.ToString(), IsReadOnly = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), Padding = new Thickness(12) } };
        window.ShowDialog();
    }
}