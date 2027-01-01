using DecyberTools.Models;
using Microsoft.Win32;

namespace DecyberTools.Services;

/// <summary>Aplicaciones que se ofrecen en la sección Instalar.</summary>
public static class SoftwareCatalog
{
    public static IEnumerable<SoftwareItem> Create() => Entries.Select(e => new SoftwareItem { Name = e.Name, Id = e.Id, Category = e.Category, Description = e.Description })
        .Append(new SoftwareItem { Name = "Firewall de Windows Defender", Id = WindowsFirewall, Category = "Seguridad", Description = "Ya instalado; suficiente para la mayoría", Website = "windowsdefender://network/" })
        .Concat(WebEntries.Select(e => new SoftwareItem { Name = e.Name, Id = new Uri(e.Website).Host.Replace("www.", ""), Category = e.Category, Description = e.Description, Website = e.Website }));

    public const string WindowsFirewall = "windows-firewall";

    /// <summary>Cortafuegos: conviene tener uno solo, así que los packs los enseñan sin marcarlos.</summary>
    public static readonly string[] Firewalls = ["Safing.Portmaster", "Henry++.simplewall", "tinywall.pados.hu", WindowsFirewall];

    /// <summary>Programas que no están en WinGet: solo se enlaza la web de su autor.</summary>
    private static readonly (string Name, string Website, string Category, string Description)[] WebEntries =
    [
        ("FileZilla", "https://filezilla-project.org/download.php?show_all=1", "Desarrollo", "Cliente FTP/SFTP"),
        ("Eclipse IDE", "https://www.eclipse.org/downloads/", "Desarrollo", "IDE para Java"),
        ("Spybot - Search & Destroy", "https://www.safer-networking.org/products/spybot-free-edition/", "Seguridad", "Antiespía"),
        ("TinyWall", "https://tinywall.pados.hu/download.php", "Seguridad", "Cortafuegos: bloquea por defecto"),
        ("CDBurnerXP", "https://cdburnerxp.se/", "Utilidades", "Grabación de discos"),
    ];

    /// <summary>Busca por nombre en la lista de programas de Windows. Devuelve la versión, "" si no consta o null si no está.</summary>
    public static string? FindInstalledVersion(string name)
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var list = root.OpenSubKey(path);
            foreach (var id in list?.GetSubKeyNames() ?? [])
            {
                using var key = list!.OpenSubKey(id);
                if (key?.GetValue("DisplayName") is string display && display.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return key.GetValue("DisplayVersion") as string ?? "";
            }
        }
        return null;
    }

    private static readonly (string Name, string Id, string Category, string Description)[] Entries =
    [
        ("Google Chrome", "Google.Chrome", "Navegadores", "Navegador de Google"),
        ("Opera", "Opera.Opera", "Navegadores", "Navegador alternativo"),
        ("Mozilla Firefox", "Mozilla.Firefox", "Navegadores", "Navegador libre de Mozilla"),
        ("Microsoft Edge", "Microsoft.Edge", "Navegadores", "Navegador de Microsoft"),
        ("Brave", "Brave.Brave", "Navegadores", "Navegador centrado en privacidad"),
        ("Vivaldi", "Vivaldi.Vivaldi", "Navegadores", "Navegador altamente configurable"),
        ("Zoom", "Zoom.Zoom", "Comunicación", "Videoconferencias"),
        ("Discord", "Discord.Discord", "Comunicación", "Chat de voz y texto"),
        ("Microsoft Teams", "Microsoft.Teams", "Comunicación", "Reuniones y colaboración"),
        ("Pidgin", "Pidgin.Pidgin", "Comunicación", "Cliente multiprotocolo de mensajería"),
        ("Mozilla Thunderbird", "Mozilla.Thunderbird", "Comunicación", "Cliente de correo de Mozilla"),
        ("Trillian", "CeruleanStudios.Trillian", "Comunicación", "Cliente de mensajería instantánea"),
        ("Telegram Desktop", "Telegram.TelegramDesktop", "Comunicación", "Cliente de Telegram para Windows"),
        ("iTunes", "Apple.iTunes", "Multimedia", "Gestor de música y dispositivos Apple"),
        ("VLC media player", "VideoLAN.VLC", "Multimedia", "Reproductor multimedia"),
        ("AIMP", "AIMP.AIMP", "Multimedia", "Reproductor de música"),
        ("foobar2000", "PeterPawlowski.foobar2000", "Multimedia", "Reproductor de audio avanzado"),
        ("Winamp", "Winamp.Winamp", "Multimedia", "Reproductor multimedia clásico"),
        ("Audacity", "Audacity.Audacity", "Multimedia", "Editor de audio"),
        ("K-Lite Codec Pack Full", "CodecGuide.K-LiteCodecPack.Full", "Multimedia", "Códecs de audio y vídeo"),
        ("GOM Player", "GOMLab.GOMPlayer", "Multimedia", "Reproductor de vídeo"),
        ("Spotify", "Spotify.Spotify", "Multimedia", "Cliente de Spotify"),
        ("MediaMonkey", "VentisMedia.MediaMonkey.2024", "Multimedia", "Organizador y reproductor musical"),
        ("HandBrake", "HandBrake.HandBrake", "Multimedia", "Conversor de vídeo"),
        ("OBS Studio", "OBSProject.OBSStudio", "Multimedia", "Grabación y retransmisión de vídeo"),
        (".NET Desktop Runtime 8 x64", "Microsoft.DotNet.DesktopRuntime.8", "Runtimes .NET", "Runtime de escritorio .NET 8"),
        (".NET Desktop Runtime 9 x64", "Microsoft.DotNet.DesktopRuntime.9", "Runtimes .NET", "Runtime de escritorio .NET 9"),
        (".NET Desktop Runtime 10 x64", "Microsoft.DotNet.DesktopRuntime.10", "Runtimes .NET", "Runtime de escritorio .NET 10"),
        ("ASP.NET Core Runtime 8 x64", "Microsoft.DotNet.AspNetCore.8", "Runtimes .NET", "Runtime ASP.NET Core 8"),
        ("ASP.NET Core Runtime 9 x64", "Microsoft.DotNet.AspNetCore.9", "Runtimes .NET", "Runtime ASP.NET Core 9"),
        ("ASP.NET Core Runtime 10 x64", "Microsoft.DotNet.AspNetCore.10", "Runtimes .NET", "Runtime ASP.NET Core 10"),
        (".NET SDK 8", "Microsoft.DotNet.SDK.8", "Runtimes .NET", "SDK de .NET 8"),
        (".NET SDK 9", "Microsoft.DotNet.SDK.9", "Runtimes .NET", "SDK de .NET 9"),
        (".NET SDK 10", "Microsoft.DotNet.SDK.10", "Runtimes .NET", "SDK de .NET 10"),
        ("Java Temurin JRE 8 x64", "EclipseAdoptium.Temurin.8.JRE", "Java", "Java Runtime Temurin 8"),
        ("Java Temurin JRE 11 x64", "EclipseAdoptium.Temurin.11.JRE", "Java", "Java Runtime Temurin 11"),
        ("Java Temurin JRE 17 x64", "EclipseAdoptium.Temurin.17.JRE", "Java", "Java Runtime Temurin 17"),
        ("Java Temurin JRE 21 x64", "EclipseAdoptium.Temurin.21.JRE", "Java", "Java Runtime Temurin 21"),
        ("Java Temurin JRE 25 x64", "EclipseAdoptium.Temurin.25.JRE", "Java", "Java Runtime Temurin 25"),
        ("JDK Temurin 8 x64", "EclipseAdoptium.Temurin.8.JDK", "Java", "Java Development Kit Temurin 8"),
        ("JDK Temurin 11 x64", "EclipseAdoptium.Temurin.11.JDK", "Java", "Java Development Kit Temurin 11"),
        ("JDK Temurin 17 x64", "EclipseAdoptium.Temurin.17.JDK", "Java", "Java Development Kit Temurin 17"),
        ("JDK Temurin 21 x64", "EclipseAdoptium.Temurin.21.JDK", "Java", "Java Development Kit Temurin 21"),
        ("JDK Temurin 25 x64", "EclipseAdoptium.Temurin.25.JDK", "Java", "Java Development Kit Temurin 25"),
        ("Amazon Corretto JDK 8", "Amazon.Corretto.8.JDK", "Java", "Amazon Corretto JDK 8"),
        ("Amazon Corretto JDK 11", "Amazon.Corretto.11.JDK", "Java", "Amazon Corretto JDK 11"),
        ("Amazon Corretto JDK 17", "Amazon.Corretto.17.JDK", "Java", "Amazon Corretto JDK 17"),
        ("Amazon Corretto JDK 21", "Amazon.Corretto.21.JDK", "Java", "Amazon Corretto JDK 21"),
        ("Amazon Corretto JDK 25", "Amazon.Corretto.25.JDK", "Java", "Amazon Corretto JDK 25"),
        ("Krita", "KDE.Krita", "Imagen", "Programa de pintura digital"),
        ("Blender", "BlenderFoundation.Blender", "Imagen", "Suite de creación 3D"),
        ("Paint.NET", "dotPDN.PaintDotNet", "Imagen", "Editor de imágenes"),
        ("GIMP", "GIMP.GIMP.3", "Imagen", "Editor de imágenes de código abierto"),
        ("IrfanView", "IrfanSkiljan.IrfanView", "Imagen", "Visor de imágenes ligero"),
        ("XnView Classic", "XnSoft.XnView.Classic", "Imagen", "Visor y organizador de imágenes"),
        ("Inkscape", "Inkscape.Inkscape", "Imagen", "Editor de gráficos vectoriales"),
        ("FastStone Image Viewer", "FastStone.Viewer", "Imagen", "Visor de imágenes"),
        ("Greenshot", "Greenshot.Greenshot", "Imagen", "Herramienta de capturas"),
        ("ShareX", "ShareX.ShareX", "Imagen", "Capturas y automatización"),
        ("Foxit PDF Reader", "Foxit.FoxitReader", "Documentos", "Lector de PDF"),
        ("LibreOffice", "TheDocumentFoundation.LibreOffice", "Documentos", "Suite ofimática libre"),
        ("SumatraPDF", "SumatraPDF.SumatraPDF", "Documentos", "Lector PDF ligero"),
        ("CutePDF Writer", "AcroSoftware.CutePDFWriter", "Documentos", "Impresora virtual PDF"),
        ("Apache OpenOffice", "Apache.OpenOffice", "Documentos", "Suite ofimática libre"),
        ("Malwarebytes", "Malwarebytes.Malwarebytes", "Seguridad", "Antimalware"),
        ("SUPERAntiSpyware", "SUPERAntiSpyware.SUPERAntiSpyware", "Seguridad", "Antispyware"),
        ("qBittorrent", "qBittorrent.qBittorrent", "Compartir archivos", "Cliente BitTorrent"),
        ("Dropbox", "Dropbox.Dropbox", "Nube", "Sincronización en la nube"),
        ("Google Drive", "Google.GoogleDrive", "Nube", "Sincronización de Google Drive"),
        ("Microsoft OneDrive", "Microsoft.OneDrive", "Nube", "Sincronización de OneDrive"),
        ("SugarSync", "IPVanish.SugarSync", "Nube", "Copia y sincronización online"),
        ("Evernote", "Evernote.Evernote", "Otros", "Notas y organización"),
        ("Google Earth Pro", "Google.EarthPro", "Otros", "Globo terráqueo y mapas"),
        ("Steam", "Valve.Steam", "Gaming", "Cliente de Steam"),
        ("Epic Games Launcher", "EpicGames.EpicGamesLauncher", "Gaming", "Tienda y launcher de Epic"),
        ("KeePass 2", "DominikReichl.KeePass", "Seguridad", "Gestor de contraseñas"),
        ("Everything", "voidtools.Everything", "Utilidades", "Buscador de archivos ultrarrápido"),
        ("NVDA", "NVAccess.NVDA", "Accesibilidad", "Lector de pantalla"),
        ("AnyDesk", "AnyDesk.AnyDesk", "Utilidades", "Escritorio remoto"),
        ("TeamViewer", "TeamViewer.TeamViewer", "Utilidades", "Acceso remoto"),
        ("ImgBurn", "LIGHTNINGUK.ImgBurn", "Utilidades", "Grabación de discos"),
        ("RealVNC Viewer", "RealVNC.VNCViewer", "Utilidades", "Visor VNC"),
        ("TightVNC", "GlavSoft.TightVNC", "Utilidades", "Escritorio remoto VNC"),
        ("TeraCopy", "CodeSector.TeraCopy", "Utilidades", "Copia avanzada de archivos"),
        ("Revo Uninstaller", "RevoUninstaller.RevoUninstaller", "Utilidades", "Desinstalador avanzado"),
        ("Launchy", "CodeJelly.Launchy", "Utilidades", "Lanzador mediante teclado"),
        ("WinDirStat", "WinDirStat.WinDirStat", "Utilidades", "Analizador de espacio en disco"),
        ("WizTree", "AntibodySoftware.WizTree", "Utilidades", "Analizador de espacio en disco"),
        ("Glary Utilities", "Glarysoft.GlaryUtilities", "Utilidades", "Herramientas de sistema"),
        ("Open-Shell", "Open-Shell.Open-Shell-Menu", "Utilidades", "Menú Inicio clásico"),
        ("CCleaner", "Piriform.CCleaner", "Utilidades", "Limpieza del sistema"),
        ("PowerToys", "Microsoft.PowerToys", "Utilidades", "Utilidades avanzadas de Microsoft"),
        ("Notepad++", "Notepad++.Notepad++", "Utilidades", "Editor de texto avanzado"),
        ("7-Zip", "7zip.7zip", "Compresión", "Compresión y descompresión de archivos"),
        ("PeaZip", "Giorgiotani.Peazip", "Compresión", "Compresor de archivos"),
        ("WinRAR", "RARLab.WinRAR", "Compresión", "Compresor de archivos"),
        ("VC++ 2015-2022 x64", "Microsoft.VCRedist.2015+.x64", "VC++ Redistributables", "Runtime Visual C++ x64"),
        ("VC++ 2015-2022 x86", "Microsoft.VCRedist.2015+.x86", "VC++ Redistributables", "Runtime Visual C++ x86"),
        ("VC++ 2015-2022 ARM64", "Microsoft.VCRedist.2015+.arm64", "VC++ Redistributables", "Runtime Visual C++ ARM64"),
        ("VC++ 2013 x64", "Microsoft.VCRedist.2013.x64", "VC++ Redistributables", "Runtime Visual C++ 2013 x64"),
        ("VC++ 2013 x86", "Microsoft.VCRedist.2013.x86", "VC++ Redistributables", "Runtime Visual C++ 2013 x86"),
        ("VC++ 2012 x64", "Microsoft.VCRedist.2012.x64", "VC++ Redistributables", "Runtime Visual C++ 2012 x64"),
        ("VC++ 2012 x86", "Microsoft.VCRedist.2012.x86", "VC++ Redistributables", "Runtime Visual C++ 2012 x86"),
        ("VC++ 2010 x64", "Microsoft.VCRedist.2010.x64", "VC++ Redistributables", "Runtime Visual C++ 2010 x64"),
        ("VC++ 2010 x86", "Microsoft.VCRedist.2010.x86", "VC++ Redistributables", "Runtime Visual C++ 2010 x86"),
        ("Python 3.14 x64", "Python.Python.3.14", "Desarrollo", "Lenguaje Python 3.14"),
        ("Git", "Git.Git", "Desarrollo", "Sistema de control de versiones"),
        ("WinSCP", "WinSCP.WinSCP", "Desarrollo", "Cliente SFTP/SCP/FTP"),
        ("PuTTY", "PuTTY.PuTTY", "Redes", "Cliente SSH y Telnet"),
        ("WinMerge", "WinMerge.WinMerge", "Desarrollo", "Comparar y fusionar archivos"),
        ("Visual Studio Code", "Microsoft.VisualStudioCode", "Desarrollo", "Editor de código de Microsoft"),
        ("Cursor", "Anysphere.Cursor", "Desarrollo", "Editor de código con IA"),
        ("Nmap", "Insecure.Nmap", "Redes", "Explorador de redes y puertos"),
        ("Advanced IP Scanner", "Famatech.AdvancedIPScanner", "Redes", "Equipos conectados a la red local"),
        ("WinMTR", "leeter.WinMTR", "Redes", "Diagnóstico de la ruta de red"),
        ("Wireshark", "WiresharkFoundation.Wireshark", "Redes", "Analizador de protocolos de red"),
        ("Rufus", "Rufus.Rufus", "Sistema", "Creación de USB arrancables"),
        ("Ventoy", "Ventoy.Ventoy", "Sistema", "USB multiboot para imágenes ISO"),
        ("Files", "FilesCommunity.Files", "Utilidades", "Explorador de archivos moderno para Windows"),
        ("LocalSend", "LocalSend.LocalSend", "Utilidades", "Transferencia local de archivos entre dispositivos"),
        ("Ditto", "Ditto.Ditto", "Utilidades", "Gestor avanzado del portapapeles"),
        ("Portmaster", "Safing.Portmaster", "Seguridad", "Cortafuegos: ve qué se conecta"),
        ("simplewall", "Henry++.simplewall", "Seguridad", "Cortafuegos muy ligero"),
        ("Bitwarden", "Bitwarden.Bitwarden", "Seguridad", "Gestor de contraseñas"),
        ("Proton Mail", "Proton.ProtonMail", "Proton", "Correo cifrado"),
        ("Proton VPN", "Proton.ProtonVPN", "Proton", "VPN con plan gratuito"),
        ("Proton Pass", "Proton.ProtonPass", "Proton", "Gestor de contraseñas"),
        ("Proton Authenticator", "Proton.ProtonAuthenticator", "Proton", "Códigos de verificación en dos pasos"),
        ("Proton Drive", "Proton.ProtonDrive", "Proton", "Almacenamiento cifrado en la nube"),
        ("Proton Meet", "Proton.ProtonMeet", "Proton", "Videollamadas cifradas"),
        ("Proton Mail Bridge", "Proton.ProtonMailBridge", "Proton", "Para Outlook o Thunderbird"),
        ("Lumo", "Proton.Lumo", "Proton", "Asistente de IA de Proton"),
        ("CrystalDiskInfo", "CrystalDewWorld.CrystalDiskInfo", "Sistema", "Información y salud SMART de discos"),
        // De Microsoft Store: WinGet las instala igual, con el identificador de la tienda.
        ("MusicBee", "9P4CLT2RJ1RS", "Multimedia", "Gestor y reproductor de música"),
        ("Avast Free Antivirus", "XPDNZJFNCR1B07", "Seguridad", "Antivirus gratuito"),
        ("AVG AntiVirus Free", "XP8BX2DWV7TF50", "Seguridad", "Antivirus gratuito"),
        ("Avira Security", "XPFD23M0L795KD", "Seguridad", "Antivirus gratuito"),
        ("FxSound", "FxSound.FxSound", "Multimedia", "Mejora y ecualización de audio"),
    ];
}
