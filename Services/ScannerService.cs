using XboxAchievementScanner.Infrastructure;
using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Services;

public sealed class ScannerService
{
    private readonly IOpenXblClient _client;
    private readonly IClassificationService _classifier;
    private readonly RateLimiter _rateLimiter;
    private readonly CacheService _cache;

    // Max chars allowed for the titleId segment of the URL.
    // Each titleId is ~10 digits + comma ≈ 11 chars. 150 * 11 = ~1650 chars, safely under typical URL limits.
    private const int MaxUrlIdChars = 1650;

    public ScannerService(
        IOpenXblClient client,
        IClassificationService classifier,
        RateLimiter rateLimiter,
        CacheService cache)
    {
        _client = client;
        _classifier = classifier;
        _rateLimiter = rateLimiter;
        _cache = cache;
    }

    public async Task<List<ClassificationResult>> RunAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        // ── Load cache ────────────────────────────────────────────────────────
        var cachedCount = await _cache.LoadAsync();
        if (cachedCount > 0)
            Console.WriteLine($"Resuming from cache: {cachedCount} titles already classified.");

        // ── Fetch all titles ──────────────────────────────────────────────────
        Console.WriteLine("Fetching title list...");
        var allTitles = await _client.GetAllTitlesAsync(ct);
        var relevantTitles = allTitles.Where(_classifier.IsRelevantTitle).ToList();

        var pending = relevantTitles
            .Where(t => !_cache.TryGet(t.TitleId, out _))
            .ToList();

        // Build URL-safe batches based on character length, not fixed count
        var batches = BuildUrlSafeBatches(pending);

        Console.WriteLine($"Total titles: {allTitles.Count} | Relevant: {relevantTitles.Count} | Pending: {pending.Count} | Cached: {cachedCount}");
        Console.WriteLine($"Rate limit: {_rateLimiter.MaxRequests} req/hour | Batches: {batches.Count}");
        Console.WriteLine();

        if (pending.Count == 0)
        {
            Console.WriteLine("All titles already classified. Using cache.");
            return [.. _cache.GetAll()];
        }

        var pendingById = pending.ToDictionary(t => t.TitleId);
        var classified = 0;

        foreach (var batch in batches)
        {
            ct.ThrowIfCancellationRequested();

            var batchById = batch.ToDictionary(t => t.TitleId);
            var (bulkSucceeded, updatedCount) = await TryBulkClassifyBatchAsync(batchById, pendingById.Count, classified, cachedCount, progress, ct);
            classified = updatedCount;

            if (!bulkSucceeded)
            {
                Console.WriteLine("Bulk endpoint unavailable for this batch, falling back to per-title.");
                foreach (var title in batch)
                {
                    ct.ThrowIfCancellationRequested();
                    var achievements = await _client.GetAchievementsForTitleAsync(title.TitleId, ct);
                    var result = Classify(title, achievements);
                    await _cache.SaveAsync(result);
                    classified++;
                    progress?.Report(new ScanProgress(
                        Current: cachedCount + classified,
                        Total: cachedCount + pendingById.Count,
                        LastResult: result,
                        RemainingSlots: _rateLimiter.RemainingSlots,
                        Strategy: "per-title"
                    ));
                }
            }
        }

        return [.. _cache.GetAll()];
    }

    /// <summary>
    /// Groups titles into batches where the joined titleId string stays under <see cref="MaxUrlIdChars"/>.
    /// </summary>
    private static List<List<GameTitle>> BuildUrlSafeBatches(List<GameTitle> titles)
    {
        var batches = new List<List<GameTitle>>();
        var current = new List<GameTitle>();
        var currentLength = 0;

        foreach (var title in titles)
        {
            // +1 for the comma separator
            var needed = title.TitleId.Length + (current.Count > 0 ? 1 : 0);

            if (current.Count > 0 && currentLength + needed > MaxUrlIdChars)
            {
                batches.Add(current);
                current = [];
                currentLength = 0;
                needed = title.TitleId.Length;
            }

            current.Add(title);
            currentLength += needed;
        }

        if (current.Count > 0)
            batches.Add(current);

        return batches;
    }

    private async Task<(bool Success, int Classified)> TryBulkClassifyBatchAsync(
        Dictionary<string, GameTitle> batchById,
        int totalPending,
        int classified,
        int cachedCount,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        var allAchievements = new List<Achievement>();
        string? continuationToken = null;
        var page = 0;

        do
        {
            ct.ThrowIfCancellationRequested();

            TitleAchievementsResponse? response = await _client.GetAchievementsForTitlesAsync(
                batchById.Keys,
                continuationToken,
                ct
            );

            if (response is null)
                return (false, classified);

            allAchievements.AddRange(response.Achievements);
            continuationToken = response.PagingInfo?.ContinuationToken;
            page++;

            Console.Write($"\r  Fetching batch ({batchById.Count} titles)... page {page} ({allAchievements.Count} achievements so far)");

        } while (!string.IsNullOrEmpty(continuationToken));

        Console.WriteLine();

        if (allAchievements.Count == 0)
            return (false, classified);

        var byTitle = allAchievements
            .Where(a => a.TitleAssociations?.Count > 0)
            .GroupBy(a => a.TitleAssociations![0].Id.ToString())
            .ToDictionary(g => g.Key, g => g.ToList());

        var results = new List<ClassificationResult>();

        foreach (var (titleId, title) in batchById)
        {
            byTitle.TryGetValue(titleId, out var achievements);
            achievements ??= [];

            var result = Classify(title, achievements);
            results.Add(result);
            classified++;

            progress?.Report(new ScanProgress(
                Current: cachedCount + classified,
                Total: cachedCount + totalPending,
                LastResult: result,
                RemainingSlots: _rateLimiter.RemainingSlots,
                Strategy: "bulk"
            ));
        }

        await _cache.SaveManyAsync(results);
        return (true, classified);
    }

    private ClassificationResult Classify(GameTitle title, List<Achievement> achievements)
    {
        var systemType = _classifier.Classify(achievements);

        var sampleId = achievements
            .Where(a => a.ProgressState != "Achieved")
            .SelectMany(a => a.Progression?.Requirements ?? [])
            .FirstOrDefault(r => r.Id != "00000000-0000-0000-0000-000000000000")
            ?.Id;

        return new ClassificationResult(
            TitleId: title.TitleId,
            Name: title.Name,
            SystemType: systemType,
            TotalAchievements: achievements.Count,
            SampleRequirementId: sampleId
        );
    }
}

public record ScanProgress(
    int Current,
    int Total,
    ClassificationResult LastResult,
    int RemainingSlots,
    string Strategy = "bulk"
);