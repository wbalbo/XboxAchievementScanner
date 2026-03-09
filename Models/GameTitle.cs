using System.Text.Json.Serialization;

namespace XboxAchievementScanner.Models;

public record GameTitle(
    [property: JsonPropertyName("titleId")] string TitleId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("devices")] List<string> Devices,
    [property: JsonPropertyName("displayImage")] string? DisplayImage,
    [property: JsonPropertyName("achievement")] TitleAchievementProgress? Achievement
);

public record TitleAchievementProgress(
    [property: JsonPropertyName("progressPercentage")] double ProgressPercentage
);

public record TitlesResponse(
    [property: JsonPropertyName("titles")] List<GameTitle> Titles
);
