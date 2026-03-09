namespace XboxAchievementScanner.Models;

public enum AchievementSystemType
{
    Unknown,
    EventBased,   // Stats 2013 — achievements may delay to unlock due to telemetry
    TitleManaged  // Stats 2017 — working fine
}

public record ClassificationResult(
    string TitleId,
    string Name,
    AchievementSystemType SystemType,
    int TotalAchievements,
    string? SampleRequirementId  // For debugging/verification purposes
)
{
    public bool MayDelayUnlock => SystemType == AchievementSystemType.EventBased;
}
