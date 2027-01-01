using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using Microsoft.Win32;

namespace DecyberTools.Services;

/// <summary>Icono original de cada programa: el incluido en Assets/Apps o, si no hay, el del programa instalado. No se descarga nada.</summary>
public static class AppIcons
{
    private const int Size = 48;
    private static readonly Lazy<Dictionary<string, string>> Bundled = new(ReadBundled);
    private static readonly ConcurrentDictionary<string, ImageSource?> Loaded = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, ImageSource?> Found = new(StringComparer.OrdinalIgnoreCase);
    private static Lazy<List<InstalledProgram>> _programs = new(ProgramUninstaller.ReadAll().ToList);

    /// <summary>Olvida lo que no se encontró y vuelve a leer los programas: puede haberse instalado después.</summary>
    public static void Forget()
    {
        _programs = new(ProgramUninstaller.ReadAll().ToList);
        foreach (var (key, icon) in Found) if (icon is null) Found.TryRemove(key, out _);
    }

    public static ImageSource? GetBundled(string id) =>
        // En los paquetes de Windows la versión forma parte del ID: se busca solo por el nombre.
        Bundled.Value.TryGetValue(id.StartsWith(@"MSIX\", StringComparison.OrdinalIgnoreCase) ? id.Split('_')[0] : id, out var file) ? Loaded.GetOrAdd(file, f => Load(new Uri($"pack://application:,,,/DecyberTools;component/Assets/Apps/{f}.png"))) : null;

    /// <summary>Lee el Registro y el disco: llamar fuera del hilo de la ventana.</summary>
    public static ImageSource? FindInstalled(string id, string name) => Found.GetOrAdd(id + "|" + name, _ =>
    {
        try
        {
            if (id == SoftwareCatalog.WindowsFirewall) return Extract(Path.Combine(Environment.SystemDirectory, "FirewallControlPanel.dll"), 0);
            if (id.StartsWith(@"MSIX\", StringComparison.OrdinalIgnoreCase)) return FromPackage(id[5..]);
            return ProgramUninstaller.Find(id, name, _programs.Value) is { } program ? FromProgram(program) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or ArgumentException or System.Xml.XmlException) { return null; }
    });

    private static Dictionary<string, string> ReadBundled()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/DecyberTools;component/Assets/Apps/iconos.txt")).Stream);
        while (reader.ReadLine() is { } line)
            if (line.Split('=', 2) is [var file, var ids]) foreach (var id in ids.Split(';')) map[id] = file;
        return map;
    }

    private static ImageSource? Load(Uri source)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.UriSource = source; image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException) { return null; }
    }

    private static ImageSource? FromProgram(InstalledProgram program)
    {
        foreach (var source in new[] { program.Icon, InstallerIcon(program.KeyPath) })
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            var text = Environment.ExpandEnvironmentVariables(source.Trim());
            var comma = text.LastIndexOf(',');
            var index = 0;
            if (comma > 1 && int.TryParse(text[(comma + 1)..], out index)) text = text[..comma];
            if (Extract(text.Trim('"', ' '), index) is { } icon) return icon;
        }
        if (program.Folder.Length == 0 || !Directory.Exists(program.Folder)) return null;
        // Sin icono declarado: el ejecutable que se llama como el programa.
        var wanted = ProgramUninstaller.Simplify(program.Name);
        var exe = Directory.EnumerateFiles(program.Folder, "*.exe").FirstOrDefault(f => ProgramUninstaller.Simplify(Path.GetFileNameWithoutExtension(f)) is { Length: > 2 } file && wanted.StartsWith(file, StringComparison.Ordinal));
        return exe is null ? null : Extract(exe, 0);
    }

    /// <summary>Los programas MSI guardan su icono aparte, con el GUID escrito al revés.</summary>
    private static string? InstallerIcon(string keyPath)
    {
        if (!Guid.TryParseExact(Path.GetFileName(keyPath), "B", out var guid)) return null;
        var bytes = guid.ToByteArray();
        var packed = string.Concat(bytes.Select(b => $"{b & 15:X}{b >> 4:X}"));
        using var key = Registry.ClassesRoot.OpenSubKey(@"Installer\Products\" + packed);
        return key?.GetValue("ProductIcon") as string;
    }

    /// <summary>Aplicaciones de la tienda y de Windows: el logotipo está en su carpeta, indicado en el manifiesto.</summary>
    private static ImageSource? FromPackage(string package)
    {
        const string repository = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        using var list = Registry.CurrentUser.OpenSubKey(repository);
        if (list is null) return null;
        if (package.EndsWith('…')) package = list.GetSubKeyNames().FirstOrDefault(n => n.StartsWith(package.TrimEnd('…'), StringComparison.OrdinalIgnoreCase)) ?? "";
        using var key = package.Length == 0 ? null : list.OpenSubKey(package);
        if (key?.GetValue("PackageRootFolder") is not string root || !File.Exists(Path.Combine(root, "AppxManifest.xml"))) return null;
        var manifest = XDocument.Load(Path.Combine(root, "AppxManifest.xml"));
        var logos = manifest.Descendants().Where(e => e.Name.LocalName == "VisualElements").Select(e => e.Attribute("Square44x44Logo")?.Value)
            .Append(manifest.Descendants().FirstOrDefault(e => e.Name.LocalName == "Logo")?.Value);
        foreach (var logo in logos)
        {
            if (string.IsNullOrEmpty(logo)) continue;
            var full = Path.GetFullPath(Path.Combine(root, logo));
            var folder = Path.GetDirectoryName(full)!;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(folder)) continue;
            var best = Directory.EnumerateFiles(folder, Path.GetFileNameWithoutExtension(full) + "*" + Path.GetExtension(full)).OrderByDescending(Score).FirstOrDefault();
            if (best is not null && Load(new Uri(best)) is BitmapSource icon) return IsWhite(icon) ? OnDark(icon) : icon;
        }
        return null;
    }

    /// <summary>Algunos componentes de Windows solo traen el logotipo en blanco, que no se vería sobre la ficha blanca.</summary>
    private static bool IsWhite(BitmapSource image)
    {
        var source = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        int visible = 0, white = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] < 100) continue;
            visible++;
            if (pixels[i] > 235 && pixels[i + 1] > 235 && pixels[i + 2] > 235) white++;
        }
        return visible > 0 && white > visible * 0.95;
    }

    private static DrawingImage OnDark(BitmapSource image)
    {
        var background = new SolidColorBrush(Color.FromRgb(0x5C, 0x64, 0x70));
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(background, null, new RectangleGeometry(new Rect(0, 0, 48, 48), 8, 8)));
        group.Children.Add(new ImageDrawing(image, new Rect(6, 6, 36, 36)));
        var result = new DrawingImage(group);
        result.Freeze();
        return result;
    }

    /// <summary>Entre las variantes de un logotipo: sin alto contraste, para fondo claro y de unos 48 píxeles.</summary>
    internal static int Score(string file)
    {
        var name = Path.GetFileName(file).ToLowerInvariant();
        var score = name.Contains("contrast-") ? -1000 : 0;
        if (name.Contains("altform-lightunplated")) score += 40;
        else if (name.Contains("altform-unplated")) score += 10;
        if (name.Contains("targetsize-48")) score += 30;
        else if (name.Contains("targetsize-64") || name.Contains("targetsize-256")) score += 25;
        else if (name.Contains("targetsize-32")) score += 15;
        else if (name.Contains("scale-200")) score += 20;
        else if (name.Contains("scale-")) score += 12;
        return score;
    }

    private static ImageSource? Extract(string file, int index)
    {
        if (!Path.IsPathFullyQualified(file) || file.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(file)) return null;
        var handles = new nint[1];
        if (PrivateExtractIcons(file, index, Size, Size, handles, null, 1, 0) is 0 or uint.MaxValue || handles[0] == 0) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { DestroyIcon(handles[0]); }
    }

    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int width, int height, [Out] nint[] icons, uint[]? ids, uint count, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
}
