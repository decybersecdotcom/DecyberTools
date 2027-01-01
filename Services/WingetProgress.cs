using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DecyberTools.Services;

/// <summary>Percent es null cuando WinGet no informa del total: entonces solo se conoce la fase y, a veces, el tamaño.</summary>
public sealed record WingetProgress(string Phase, double? Percent = null, string Amount = "");

/// <summary>
/// Deduce el avance de WinGet de su salida y, mientras descarga, del archivo que va dejando en su carpeta temporal.
/// Las versiones recientes no escriben la barra de progreso si la salida no es una consola, así que la carpeta es
/// a menudo la única pista.
/// </summary>
internal sealed partial class WingetProgressReader(IProgress<WingetProgress> target)
{
    public const string Preparing = "Preparando", Downloading = "Descargando", Installing = "Instalando", Removing = "Retirando la versión anterior";

    private readonly Lock _gate = new();
    private readonly StringBuilder _line = new();
    private WingetProgress _last = new("");
    private long _seenBytes = -1;
    private bool _growing;

    public void Report(string phase) { lock (_gate) Send(new(phase)); }

    public void Feed(ReadOnlySpan<char> text)
    {
        lock (_gate)
        {
            foreach (var c in text)
            {
                if (c is not ('\r' or '\n')) { _line.Append(c); continue; }
                ReadLine(_line.ToString());
                _line.Clear();
            }
            // Cada fotograma de la barra empieza con \r, así que el más reciente aún no está cerrado.
            if (_line.Length > 0) ReadFrame(_line.ToString());
        }
    }

    private void ReadLine(string line)
    {
        if (ReadFrame(line) || string.IsNullOrWhiteSpace(line)) return;
        if (DownloadLine().IsMatch(line)) { _seenBytes = -1; _growing = false; Send(new(Downloading)); }
        else if (RemoveLine().IsMatch(line)) Send(new(Removing));
        else if (InstallLine().IsMatch(line)) Send(new(Installing));
    }

    private bool ReadFrame(string text)
    {
        if (Amounts().Match(text) is { Success: true } m)
        {
            double done = ToBytes(m.Groups[1].Value, m.Groups[2].Value), total = ToBytes(m.Groups[3].Value, m.Groups[4].Value);
            if (total > 0) Send(new(Downloading, Math.Clamp(done / total * 100, 0, 100), $"{Size(done)} de {Size(total)}"));
            return true;
        }
        if (PercentOnly().Match(text) is not { Success: true } p) return false;
        Send(new(_last.Phase.Length == 0 ? Preparing : _last.Phase, Math.Min(100, int.Parse(p.Groups[1].Value))));
        return true;
    }

    /// <summary>Revisa la carpeta temporal del paquete; solo cuenta lo escrito desde que empezó la operación.</summary>
    public void CheckFolder(string root, string id, DateTime startedUtc)
    {
        FileInfo? file;
        try
        {
            if (!Directory.Exists(root)) return;
            file = new DirectoryInfo(root).EnumerateDirectories(id + ".*").SelectMany(d => d.EnumerateFiles("*", SearchOption.AllDirectories))
                .Where(f => f.LastWriteTimeUtc >= startedUtc || f.CreationTimeUtc >= startedUtc).MaxBy(f => f.CreationTimeUtc);
            if (file is null) return;
            file.Refresh();
            if (!file.Exists) return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

        lock (_gate)
        {
            if (_last.Percent is not null || _last.Phase is Installing or Removing) return;
            // WinGet pone el nombre definitivo, con su extensión, cuando la descarga está completa y verificada.
            if (file.Extension.Length > 1 && !file.Extension.Equals(".tmp", StringComparison.OrdinalIgnoreCase)) { Send(new(Installing)); return; }
            // Windows puede reservar el tamaño completo de golpe: solo es avance si se ve crecer más de una vez.
            if (_seenBytes > 0 && file.Length > _seenBytes) { if (_growing) Send(new(Downloading, null, $"{Size(file.Length)} descargados")); _growing = true; }
            else if (_last.Phase != Downloading) Send(new(Downloading));
            else if (!_growing && file.Length > 0 && _last.Amount.Length == 0) Send(new(Downloading, null, $"archivo de {Size(file.Length)}"));
            _seenBytes = file.Length;
        }
    }

    private void Send(WingetProgress value)
    {
        if (value == _last) return;
        _last = value;
        target.Report(value);
    }

    /// <summary>Quita los fotogramas de la barra de progreso para que el registro se pueda leer.</summary>
    public static string Clean(string output) => string.Join(Environment.NewLine, output.Split('\n')
        .Select(l => l.Split('\r').LastOrDefault(s => s.Trim().Length > 1 && !Amounts().IsMatch(s) && !PercentOnly().IsMatch(s)))
        .Where(l => l is not null).Select(l => l!.TrimEnd()));

    private static double ToBytes(string number, string unit) =>
        double.Parse(number.Replace(',', '.'), CultureInfo.InvariantCulture) * unit switch { "KB" => 1024d, "MB" => 1048576d, "GB" => 1073741824d, _ => 1d };

    internal static string Size(double bytes) => bytes >= 1073741824 ? $"{bytes / 1073741824:0.0} GB" : bytes >= 10485760 ? $"{bytes / 1048576:0} MB" : bytes >= 1048576 ? $"{bytes / 1048576:0.0} MB" : $"{bytes / 1024:0} KB";

    [GeneratedRegex(@"(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)\s*/\s*(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)\b")] private static partial Regex Amounts();
    [GeneratedRegex(@"^\W*(\d{1,3})\s?%\s*$")] private static partial Regex PercentOnly();
    [GeneratedRegex(@"^\s*(Descargando|Downloading)\b", RegexOptions.IgnoreCase)] private static partial Regex DownloadLine();
    [GeneratedRegex(@"(Iniciando|Starting)\b.*\b(desinstalación|uninstall)", RegexOptions.IgnoreCase)] private static partial Regex RemoveLine();
    [GeneratedRegex(@"(Iniciando|Starting)\b.*\b(instalación|install)", RegexOptions.IgnoreCase)] private static partial Regex InstallLine();
}

/// <summary>Reenvía el avance en el mismo hilo que lo produce.</summary>
internal sealed class RelayProgress(Action<WingetProgress> action) : IProgress<WingetProgress>
{
    public void Report(WingetProgress value) => action(value);
}
