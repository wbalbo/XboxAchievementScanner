using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Services;

public interface IOpenXblClient
{
    /// <summary>
    /// Fetches all game titles from the authenticated user's achievement list.
    /// GET /api/v2/achievements
    /// </summary>
    Task<List<GameTitle>> GetAllTitlesAsync(CancellationToken ct = default);

    /// <summary>
    /// Fetches all achievements for a specific title.
    /// GET /api/v2/achievements/title/{titleId}
    /// </summary>
    Task<List<Achievement>> GetAchievementsForTitleAsync(string titleId, CancellationToken ct = default);

    /// <summary>
    /// Fetches achievements for multiple titles. On first call pass no token.
    /// On subsequent pages pass the continuationToken from the previous response —
    /// the IDs are always included so the API knows the full context.
    /// GET /api/v2/achievements/title/{id1},{id2},...[?continuationToken=...]
    /// </summary>
    Task<TitleAchievementsResponse?> GetAchievementsForTitlesAsync(
        IEnumerable<string> titleIds,
        string? continuationToken = null,
        CancellationToken ct = default);
}
