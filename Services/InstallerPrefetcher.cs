using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace DecyberTools.Services;

public sealed record InstallerInfo(string Id, string Version, string Url, string Sha256);

/// <summary>
/// Descarga los instaladores por orden mientras se instalan los anteriores y los deja donde los busca WinGet
/// (%TEMP%\WinGet\Id.Versión\SHA256). WinGet vuelve a comprobar el hash antes de usarlos; si algo falla aquí,
/// o el instalador que elige es otro, simplemente lo descarga él.
/// </summary>
public sealed partial class InstallerPrefetcher : IAsyncDisposable
{
    public const string Ready = "Descargada";

    private sealed class Entry
    {
        public readonly TaskCompletionSource<bool> Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile IProgress<WingetProgress>? Waiter;
        public volatile WingetProgress? Last;
    }

    private static readonly HttpClient Http = CreateClient();
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(60);
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private bool _disposed;

    /// <param name="hold">Mientras sea true no se empiezan descargas nuevas, salvo la que ya se está esperando.</param>
    /// <param name="report">Avance por paquete; null significa que no se pudo adelantar.</param>
    public InstallerPrefetcher(IReadOnlyList<string> ids, Func<string, Task<InstallerInfo?>> resolve, Func<bool> hold, IProgress<(string Id, WingetProgress? Value)> report)
    {
        foreach (var id in ids) _entries[id] = new Entry();
        _worker = Task.Run(async () =>
        {
            foreach (var (id, entry) in _entries)
            {
                var ok = false;
                try
                {
                    while (hold() && entry.Waiter is null) await Task.Delay(200, _stop.Token);
                    _stop.Token.ThrowIfCancellationRequested();
                    if (await resolve(id) is { } info) ok = await DownloadAsync(info, p => { entry.Last = p; entry.Waiter?.Report(p); report.Report((id, p)); }, _stop.Token);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException or UriFormatException) { }
                if (!_stop.IsCancellationRequested) report.Report((id, ok ? new WingetProgress(Ready) : null));
                entry.Done.TrySetResult(ok);
            }
        });
    }

    /// <summary>Espera la descarga de un paquete. Devuelve false si tendrá que hacerla WinGet.</summary>
    public async Task<bool> WaitAsync(string id, IProgress<WingetProgress> progress)
    {
        if (!_entries.TryGetValue(id, out var entry)) return false;
        entry.Waiter = progress;
        if (!entry.Done.Task.IsCompleted && entry.Last is { } last) progress.Report(last);
        return await entry.Done.Task;
    }

    private static async Task<bool> DownloadAsync(InstallerInfo info, Action<WingetProgress> report, CancellationToken stop)
    {
        var name = $"{info.Id}.{info.Version}";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
        var target = Path.Combine(Path.GetTempPath(), "WinGet", name, info.Sha256.ToLowerInvariant());
        if (File.Exists(target) && await HashMatchesAsync(target, info.Sha256, stop)) return true;

        var folder = Path.Combine(Path.GetTempPath(), "DecyberTools");
        Directory.CreateDirectory(folder);
        // Restos de una descarga cortada al cerrar la aplicación.
        foreach (var old in Directory.EnumerateFiles(folder, "*.part").Where(f => File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddHours(-1)))
            try { File.Delete(old); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        var part = Path.Combine(folder, $"{Guid.NewGuid():N}.part");
        try
        {
            report(new(WingetProgressReader.Downloading));
            using var response = await Http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, stop);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(stop))
            await using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, true))
            {
                var buffer = new byte[1 << 16];
                long done = 0;
                var clock = Stopwatch.StartNew();
                var shown = TimeSpan.FromSeconds(-1);
                while (true)
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    idle.CancelAfter(ReadTimeout);
                    var read = await source.ReadAsync(buffer, idle.Token);
                    if (read == 0) break;
                    await file.WriteAsync(buffer.AsMemory(0, read), stop);
                    hash.AppendData(buffer, 0, read);
                    done += read;
                    if (clock.Elapsed - shown < TimeSpan.FromMilliseconds(300) && done != total) continue;
                    shown = clock.Elapsed;
                    report(total is > 0
                        ? new(WingetProgressReader.Downloading, Math.Min(100, done * 100d / total.Value), $"{WingetProgressReader.Size(done)} de {WingetProgressReader.Size(total.Value)}")
                        : new(WingetProgressReader.Downloading, null, $"{WingetProgressReader.Size(done)} descargados"));
                }
            }
            if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(info.Sha256, StringComparison.OrdinalIgnoreCase)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(part, target, true);
            return true;
        }
        finally { try { File.Delete(part); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }

    private static async Task<bool> HashMatchesAsync(string path, string sha256, CancellationToken stop)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(file, stop)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Lee la ficha de «winget show». Devuelve null si no hay un instalador descargable y verificable.</summary>
    internal static InstallerInfo? Parse(string id, string output)
    {
        string version = "", url = "", sha = "";
        foreach (var line in output.Split('\n').Select(l => l.TrimEnd()))
        {
            if (version.Length == 0 && VersionLine().Match(line) is { Success: true } v) version = v.Groups[1].Value;
            else if (UrlLine().Match(line) is { Success: true } u) url = u.Groups[1].Value;
            else if (HashLine().Match(line) is { Success: true } h) sha = h.Groups[1].Value;
        }
        // Los paquetes MSIX los instala Windows directamente desde la dirección: adelantarlos no sirve.
        return version.Length == 0 || url.Length == 0 || sha.Length == 0 || MsixUrl().IsMatch(url) ? null : new(id, version, url, sha);
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DecyberTools");
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await _stop.CancelAsync();
        await _worker;
        _stop.Dispose();
    }

    [GeneratedRegex(@"^(?:Versión|Version)\s*:\s*(\S.*)$")] private static partial Regex VersionLine();
    [GeneratedRegex(@"^\s+[^:]*(?:instalador|installer)[^:]*:\s*(https?://\S+)$", RegexOptions.IgnoreCase)] private static partial Regex UrlLine();
    [GeneratedRegex(@"^\s+[^:]*SHA256[^:]*:\s*([0-9a-f]{64})$", RegexOptions.IgnoreCase)] private static partial Regex HashLine();
    [GeneratedRegex(@"\.(msix|appx)(bundle)?(\?|$)", RegexOptions.IgnoreCase)] private static partial Regex MsixUrl();
}
