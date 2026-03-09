using System.Text.Json.Serialization;

namespace XboxAchievementScanner.Models;

public record Achievement(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("progressState")] string ProgressState,
    [property: JsonPropertyName("progression")] AchievementProgression? Progression,
    [property: JsonPropertyName("titleAssociations")] List<TitleAssociation>? TitleAssociations
);

public record TitleAssociation(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("id")] long Id
);

public record AchievementProgression(
    [property: JsonPropertyName("requirements")] List<AchievementRequirement>? Requirements,
    [property: JsonPropertyName("timeUnlocked")] string? TimeUnlocked
);

public record AchievementRequirement(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("current")] string? Current,
    [property: JsonPropertyName("target")] string? Target,
    [property: JsonPropertyName("operationType")] string? OperationType,
    [property: JsonPropertyName("valueType")] string? ValueType,
    [property: JsonPropertyName("ruleParticipationType")] string? RuleParticipationType
);

public record TitleAchievementsResponse(
    [property: JsonPropertyName("achievements")] List<Achievement> Achievements,
    [property: JsonPropertyName("pagingInfo")] PagingInfo? PagingInfo
);

public record PagingInfo(
    [property: JsonPropertyName("continuationToken")] string? ContinuationToken,
    [property: JsonPropertyName("totalRecords")] int TotalRecords
);
