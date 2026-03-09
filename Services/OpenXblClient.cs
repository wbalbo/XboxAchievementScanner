using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using XboxAchievementScanner.Infrastructure;
using XboxAchievementScanner.Models;

namespace XboxAchievementScanner.Services;

public sealed class OpenXblClient : IOpenXblClient
{
    private readonly HttpClient _http;
    private readonly RateLimiter _rateLimiter;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public OpenXblClient(HttpClient http, RateLimiter rateLimiter)
    {
        _http = http;
        _rateLimiter = rateLimiter;
    }

    public async Task<List<GameTitle>> GetAllTitlesAsync(CancellationToken ct = default)
    {
        await _rateLimiter.WaitForSlotAsync(ct);

        var response = await _http.GetFromJsonAsync<TitlesResponse>(
            "api/v2/achievements",
            JsonOptions,
            ct
        );

        return response?.Titles ?? [];
    }

    public async Task<List<Achievement>> GetAchievementsForTitleAsync(string titleId, CancellationToken ct = default)
    {
        await _rateLimiter.WaitForSlotAsync(ct);

        try
        {
            var response = await _http.GetFromJsonAsync<TitleAchievementsResponse>(
                $"api/v2/achievements/title/{titleId}",
                JsonOptions,
                ct
            );

            return response?.Achievements ?? [];
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return [];
        }
    }

    public async Task<TitleAchievementsResponse?> GetAchievementsForTitlesAsync(
        IEnumerable<string> titleIds,
        string? continuationToken = null,
        CancellationToken ct = default)
    {
        await _rateLimiter.WaitForSlotAsync(ct);

        try
        {
            var ids = string.Join(",", titleIds);
            var url = $"api/v2/achievements/title/{ids}";

            if (!string.IsNullOrEmpty(continuationToken))
                url += $"?continuationToken={HttpUtility.UrlEncode(continuationToken)}";

            return await _http.GetFromJsonAsync<TitleAchievementsResponse>(url, JsonOptions, ct);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public async Task<TitleAchievementsResponse?> GetAchievementsPageAsync(
        string continuationToken,
        CancellationToken ct = default)
    {
        await _rateLimiter.WaitForSlotAsync(ct);

        try
        {
            var encoded = HttpUtility.UrlEncode(continuationToken);
            return await _http.GetFromJsonAsync<TitleAchievementsResponse>(
                $"api/v2/achievements/title?continuationToken={encoded}",
                JsonOptions,
                ct
            );
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}