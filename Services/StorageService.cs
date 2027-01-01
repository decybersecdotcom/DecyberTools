using System.IO;
using System.Text.Json;
using DecyberTools.Models;

namespace DecyberTools.Services;

public sealed class StorageService
{
    private readonly string _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DecyberTools");
    private string SettingsPath => Path.Combine(_folder, "settings.json");
    private string HistoryPath => Path.Combine(_folder, "history.json");
    private string FavoritesPath => Path.Combine(_folder, "tweak-favorites.json");
    private string IgnoredAppsPath => Path.Combine(_folder, "ignored-update-apps.json");
    private string IgnoredVersionsPath => Path.Combine(_folder, "ignored-update-versions.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public AppSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions) ?? new AppSettings();
        }
        catch { return new AppSettings(); }
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    public List<HistoryEntry> LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return [];
            return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(HistoryPath), JsonOptions) ?? [];
        }
        catch { return []; }
    }

    public void SaveHistory(IEnumerable<HistoryEntry> entries)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(HistoryPath, JsonSerializer.Serialize(entries, JsonOptions));
    }


    public HashSet<string> LoadTweakFavorites()
    {
        try
        {
            if (!File.Exists(FavoritesPath)) return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ids = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FavoritesPath), JsonOptions) ?? [];
            return new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        }
        catch { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
    }

    public void SaveTweakFavorites(IEnumerable<string> ids)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FavoritesPath, JsonSerializer.Serialize(ids.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x), JsonOptions));
    }


    public HashSet<string> LoadIgnoredUpdateApps() => LoadStringSet(IgnoredAppsPath);
    public void SaveIgnoredUpdateApps(IEnumerable<string> ids) => SaveStringSet(IgnoredAppsPath, ids);

    public HashSet<string> LoadIgnoredUpdateVersions() => LoadStringSet(IgnoredVersionsPath);
    public void SaveIgnoredUpdateVersions(IEnumerable<string> values) => SaveStringSet(IgnoredVersionsPath, values);

    private HashSet<string> LoadStringSet(string path)
    {
        try
        {
            if (!File.Exists(path)) return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var values = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path), JsonOptions) ?? [];
            return new HashSet<string>(values, StringComparer.OrdinalIgnoreCase);
        }
        catch { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
    }

    private void SaveStringSet(string path, IEnumerable<string> values)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, JsonSerializer.Serialize(values.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x), JsonOptions));
    }

    public void ClearHistory()
    {
        if (File.Exists(HistoryPath)) File.Delete(HistoryPath);
    }
}
