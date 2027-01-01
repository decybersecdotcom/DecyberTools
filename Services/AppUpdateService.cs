using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace DecyberTools.Services;

public sealed record AppUpdate(Version Version, string SetupUrl, string Sha256, string PageUrl);

/// <summary>Busca en GitHub la última versión publicada de Decyber Tools, la descarga y la instala. Los borradores no cuentan.</summary>
public static class AppUpdateService
{
    private const string LatestUrl = "https://api.github.com/repos/decybersecdotcom/DecyberTools/releases/latest";
    private const string TrustedDownloads = "https://github.com/decybersecdotcom/DecyberTools/releases/download/";
    public const string ReleasesPage = "https://github.com/decybersecdotcom/DecyberTools/releases/latest";
    private const string SetupName = "WinGetbydecybersec-setup.exe";

    private static readonly HttpClient Http = CreateClient();
    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DecyberTools", "actualizacion");

    public static Version Current => Normalize(typeof(AppUpdateService).Assembly.GetName().Version!);

    /// <summary>El instalador deja su desinstalador junto al lanzador. La copia del ZIP no lo tiene y no se puede actualizar así.</summary>
    public static bool IsInstalled => File.Exists(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "unins000.exe")));

    /// <summary>Devuelve null si no hay nada más nuevo.</summary>
    public static async Task<AppUpdate?> CheckAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var response = await Http.GetAsync(LatestUrl, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null; // aún no hay versiones publicadas
        response.EnsureSuccessStatusCode();
        if (Parse(await response.Content.ReadAsStringAsync(timeout.Token), Current) is not { } found) return null;
        var sums = await Http.GetStringAsync(found.SumsUrl, timeout.Token);
        return FindHash(sums) is { } hash ? new AppUpdate(found.Version, found.SetupUrl, hash, found.PageUrl)
            : throw new InvalidOperationException("La versión publicada no incluye la huella del instalador.");
    }

    internal static (Version Version, string SetupUrl, string SumsUrl, string PageUrl)? Parse(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v', 'V'), out var version) || Normalize(version) <= current) return null;
        string setup = "", sums = "";
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var url = asset.GetProperty("browser_download_url").GetString() ?? "";
            if (!url.StartsWith(TrustedDownloads, StringComparison.OrdinalIgnoreCase)) continue;
            if (asset.GetProperty("name").GetString() == SetupName) setup = url;
            if (asset.GetProperty("name").GetString() == "SHA256SUMS.txt") sums = url;
        }
        if (setup.Length == 0 || sums.Length == 0) throw new InvalidOperationException("La versión publicada no incluye el instalador.");
        return (Normalize(version), setup, sums, ReleasesPage);
    }

    internal static string? FindHash(string sums) => sums.Split('\n')
        .Select(l => l.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .FirstOrDefault(p => p.Length == 2 && p[1] == SetupName && p[0].Length == 64 && p[0].All(char.IsAsciiHexDigit))?[0];

    /// <summary>Descarga el instalador, o aprovecha el que ya se descargó. Devuelve su ruta.</summary>
    public static async Task<string> DownloadAsync(AppUpdate update, IProgress<int>? progress = null)
    {
        var folder = Path.Combine(Folder, update.Version.ToString());
        if (Directory.Exists(Folder))
            foreach (var old in Directory.GetDirectories(Folder).Where(d => !d.Equals(folder, StringComparison.OrdinalIgnoreCase)))
                try { Directory.Delete(old, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, SetupName);
        if (File.Exists(target))
        {
            await using var existing = File.OpenRead(target);
            if (await MatchesAsync(existing, update.Sha256)) return target;
        }

        var part = target + ".part";
        using (var response = await Http.GetAsync(update.SetupUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var file = new FileStream(part, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            var buffer = new byte[1 << 16];
            long done = 0;
            while (true)
            {
                using var idle = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                var read = await source.ReadAsync(buffer, idle.Token);
                if (read == 0) break;
                await file.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if (total > 0) progress?.Report((int)Math.Min(100, done * 100 / total));
            }
            file.Position = 0;
            if (!await MatchesAsync(file, update.Sha256)) throw new InvalidOperationException("El instalador descargado no coincide con el publicado y no se usará.");
        }
        File.Move(part, target, true);
        return target;
    }

    /// <summary>
    /// Lanza el instalador, que cierra esta aplicación y la vuelve a abrir al terminar. Si este método llega a volver,
    /// es que no se ha actualizado: se canceló el permiso de administrador o falló.
    /// </summary>
    public static async Task RunInstallerAsync(string path, AppUpdate update)
    {
        // Abierto sin permitir escritura, para que nadie lo cambie entre la comprobación y la ejecución.
        await using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!await MatchesAsync(locked, update.Sha256)) throw new InvalidOperationException("El instalador ha cambiado desde que se descargó y no se usará.");
        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
        using var setup = Process.Start(new ProcessStartInfo(path, $"/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /ACTUALIZAR=1 /DIR=\"{folder}\"") { UseShellExecute = true })!;
        await setup.WaitForExitAsync();
    }

    private static async Task<bool> MatchesAsync(Stream stream, string sha256)
        => Convert.ToHexString(await SHA256.HashDataAsync(stream)).Equals(sha256, StringComparison.OrdinalIgnoreCase);

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DecyberTools");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json, */*");
        return client;
    }
}
