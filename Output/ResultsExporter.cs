using System.Text.Json;
using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Output;

public sealed class ResultsExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public async Task ExportAsync(List<ClassificationResult> results, string outputPath)
    {
        Directory.CreateDirectory(outputPath);

        var eventBased = results.Where(r => r.SystemType == AchievementSystemType.EventBased).OrderBy(r => r.Name).ToList();
        var titleManaged = results.Where(r => r.SystemType == AchievementSystemType.TitleManaged).OrderBy(r => r.Name).ToList();
        var unknown = results.Where(r => r.SystemType == AchievementSystemType.Unknown).OrderBy(r => r.Name).ToList();

        // Full JSON export
        var fullPath = Path.Combine(outputPath, "full_results.json");
        await File.WriteAllTextAsync(fullPath, JsonSerializer.Serialize(results.OrderBy(r => r.Name), JsonOptions));

        // Event-based — achievements may delay to unlock
        var eventPath = Path.Combine(outputPath, "event_based.json");
        await File.WriteAllTextAsync(eventPath, JsonSerializer.Serialize(eventBased, JsonOptions));

        // Title-managed only (working fine)
        var titlePath = Path.Combine(outputPath, "title_managed.json");
        await File.WriteAllTextAsync(titlePath, JsonSerializer.Serialize(titleManaged, JsonOptions));

        // Human-readable summary
        var summaryPath = Path.Combine(outputPath, "summary.txt");
        await WriteSummaryAsync(summaryPath, eventBased, titleManaged, unknown);

        Console.WriteLine();
        Console.WriteLine($"Results saved to: {Path.GetFullPath(outputPath)}");
        Console.WriteLine($"  full_results.json  — all {results.Count} titles");
        Console.WriteLine($"  event_based.json   — {eventBased.Count} titles (may delay to unlock)");
        Console.WriteLine($"  title_managed.json — {titleManaged.Count} titles (working)");
        Console.WriteLine($"  summary.txt        — human-readable breakdown");
    }

    private static async Task WriteSummaryAsync(
        string path,
        List<ClassificationResult> eventBased,
        List<ClassificationResult> titleManaged,
        List<ClassificationResult> unknown)
    {
        await using var writer = new StreamWriter(path);

        await writer.WriteLineAsync("=== Xbox Achievement Scanner — Results ===");
        await writer.WriteLineAsync($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        await writer.WriteLineAsync();
        await writer.WriteLineAsync($"Event-Based (Stats 2013 — may delay to unlock): {eventBased.Count}");
        await writer.WriteLineAsync($"Title-Managed (Stats 2017 — working):         {titleManaged.Count}");
        await writer.WriteLineAsync($"Unknown (no achievements or inconclusive):     {unknown.Count}");
        await writer.WriteLineAsync();

        await writer.WriteLineAsync("--- EVENT-BASED GAMES (may delay to unlock) ---");
        foreach (var r in eventBased)
            await writer.WriteLineAsync($"  [{r.TitleId}] {r.Name} ({r.TotalAchievements} achievements)");

        await writer.WriteLineAsync();
        await writer.WriteLineAsync("--- TITLE-MANAGED GAMES (working fine) ---");
        foreach (var r in titleManaged)
            await writer.WriteLineAsync($"  [{r.TitleId}] {r.Name} ({r.TotalAchievements} achievements)");

        if (unknown.Count > 0)
        {
            await writer.WriteLineAsync();
            await writer.WriteLineAsync("--- UNKNOWN (could not classify) ---");
            foreach (var r in unknown)
                await writer.WriteLineAsync($"  [{r.TitleId}] {r.Name}");
        }
    }
}
