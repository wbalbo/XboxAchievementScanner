using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Services;

public interface IClassificationService
{
    /// <summary>
    /// Classifies a set of achievements as event-based or title-managed.
    /// </summary>
    AchievementSystemType Classify(List<Achievement> achievements);

    /// <summary>
    /// Returns true if a game title should be included in the scan
    /// based on its supported devices.
    /// </summary>
    bool IsRelevantTitle(GameTitle title);
}

public sealed class ClassificationService : IClassificationService
{
    // Devices that indicate a modern Xbox/PC title we care about
    private static readonly HashSet<string> RelevantDevices =
        new(StringComparer.OrdinalIgnoreCase) { "XboxOne", "XboxSeries", "PC" };

    // At least one of these must be present — we never want PC-only or 360-only
    private static readonly HashSet<string> RequiredDevices =
        new(StringComparer.OrdinalIgnoreCase) { "XboxOne", "XboxSeries" };

    private const string ZeroUuid = "00000000-0000-0000-0000-000000000000";

    public bool IsRelevantTitle(GameTitle title)
    {
        if (title.Devices is null or { Count: 0 })
            return false;

        // Skip already 100% completed games
        if (title.Achievement?.ProgressPercentage >= 100)
            return false;

        // Must have at least one console-generation device (not PC/360-only)
        return title.Devices.Any(d => RequiredDevices.Contains(d));
    }

    public AchievementSystemType Classify(List<Achievement> achievements)
    {
        if (achievements is null or { Count: 0 })
            return AchievementSystemType.Unknown;

        // Focus on NotStarted achievements to avoid unlocked ones clearing requirements
        var candidates = achievements
            .Where(a => a.ProgressState != "Achieved")
            .ToList();

        // If everything is unlocked, fall back to all achievements
        if (candidates.Count == 0)
            candidates = achievements;

        foreach (var achievement in candidates)
        {
            var requirements = achievement.Progression?.Requirements;

            if (requirements is null or { Count: 0 })
                continue; // null/empty → not event-based, keep looking

            // Check if any requirement has a real (non-zero) UUID
            if (requirements.Any(r => !string.IsNullOrWhiteSpace(r.Id) && r.Id != ZeroUuid))
                return AchievementSystemType.EventBased;
        }

        return AchievementSystemType.TitleManaged;
    }
}
