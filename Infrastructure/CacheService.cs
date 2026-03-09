using System.Text.Json;
using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Infrastructure;

/// <summary>
/// Simple JSON file-based cache. Zero cost, zero dependencies.
/// Keyed by titleId. Survives Ctrl+C — resume from where you left off.
/// </summary>
public sealed class CacheService
{
    private readonly string _cacheFilePath;
    private Dictionary<string, ClassificationResult> _cache = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public CacheService(string outputPath)
    {
        Directory.CreateDirectory(outputPath);
        _cacheFilePath = Path.Combine(outputPath, ".cache.json");
    }

    public int Count => _cache.Count;

    /// <summary>
    /// Loads existing cache from disk. Returns number of entries loaded.
    /// </summary>
    public async Task<int> LoadAsync()
    {
        if (!File.Exists(_cacheFilePath))
            return 0;

        try
        {
            var json = await File.ReadAllTextAsync(_cacheFilePath);
            _cache = JsonSerializer.Deserialize<Dictionary<string, ClassificationResult>>(json, JsonOptions)
                     ?? new Dictionary<string, ClassificationResult>();
            return _cache.Count;
        }
        catch
        {
            // Corrupt cache — start fresh
            _cache = new Dictionary<string, ClassificationResult>();
            return 0;
        }
    }

    public bool TryGet(string titleId, out ClassificationResult? result)
        => _cache.TryGetValue(titleId, out result);

    /// <summary>
    /// Saves a single result and flushes to disk immediately.
    /// This way even a crash mid-scan preserves progress.
    /// </summary>
    public async Task SaveAsync(ClassificationResult result)
    {
        _cache[result.TitleId] = result;
        await FlushAsync();
    }

    /// <summary>
    /// Bulk-save for when we classify multiple titles from a batch response.
    /// </summary>
    public async Task SaveManyAsync(IEnumerable<ClassificationResult> results)
    {
        foreach (var result in results)
            _cache[result.TitleId] = result;

        await FlushAsync();
    }

    public IReadOnlyCollection<ClassificationResult> GetAll()
        => _cache.Values;

    private async Task FlushAsync()
    {
        var json = JsonSerializer.Serialize(_cache, JsonOptions);
        // Write to temp file first, then rename — atomic-ish, avoids corruption on crash
        var tempPath = _cacheFilePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json);
        File.Move(tempPath, _cacheFilePath, overwrite: true);
    }

    public void Clear()
    {
        _cache.Clear();
        if (File.Exists(_cacheFilePath))
            File.Delete(_cacheFilePath);
    }
}
