using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using XboxAchievementScanner.Infrastructure;
using XboxAchievementScanner.Models;
using XboxAchievementScanner.Output;
using XboxAchievementScanner.Services;

// ── Configuration ───────────────────────────────────────────────────────────

var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()          // OPENXBL__APITOKEN=...
    .AddCommandLine(args)               // --OpenXbl:ApiToken=...
    .Build();

var apiToken = configuration["OpenXbl:ApiToken"];
if (string.IsNullOrWhiteSpace(apiToken))
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("Error: OpenXBL API token not found.");
    Console.ResetColor();
    Console.WriteLine();
    Console.WriteLine("Provide it via one of:");
    Console.WriteLine("  1. appsettings.json       → \"OpenXbl\": { \"ApiToken\": \"your-token\" }");
    Console.WriteLine("  2. Environment variable   → OPENXBL__APITOKEN=your-token");
    Console.WriteLine("  3. Command line argument  → --OpenXbl:ApiToken=your-token");
    return 1;
}

var baseUrl         = configuration["OpenXbl:BaseUrl"] ?? "https://xbl.io/";
var requestsPerHour = configuration.GetValue<int?>("OpenXbl:RequestsPerHour") ?? 150;
var outputPath      = configuration["Scanner:OutputPath"] ?? "results";
var batchSize       = configuration.GetValue<int?>("Scanner:BatchSize") ?? 10;
var clearCache      = configuration.GetValue<bool>("Scanner:ClearCache");

// ── Dependency Injection ────────────────────────────────────────────────────

var services = new ServiceCollection();

services.AddSingleton<RateLimiter>(_ => new RateLimiter(requestsPerHour, TimeSpan.FromHours(1)));
services.AddSingleton<CacheService>(_ => new CacheService(outputPath));
services.AddSingleton<IClassificationService, ClassificationService>();
services.AddSingleton<ScannerService>(sp => new ScannerService(
    sp.GetRequiredService<IOpenXblClient>(),
    sp.GetRequiredService<IClassificationService>(),
    sp.GetRequiredService<RateLimiter>(),
    sp.GetRequiredService<CacheService>()
));
services.AddSingleton<ResultsExporter>();

services.AddHttpClient<IOpenXblClient, OpenXblClient>(client =>
{
    client.BaseAddress = new Uri(baseUrl);
    client.DefaultRequestHeaders.Add("X-Authorization", apiToken);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(30);
});

var provider = services.BuildServiceProvider();

// ── Banner ──────────────────────────────────────────────────────────────────

Console.WriteLine("╔══════════════════════════════════════════╗");
Console.WriteLine("║    Xbox Achievement System Scanner       ║");
Console.WriteLine("╚══════════════════════════════════════════╝");
Console.WriteLine($"Rate limit : {requestsPerHour} req/hour");
Console.WriteLine($"Batch size : {batchSize} titles per bulk request");
Console.WriteLine($"Output     : {Path.GetFullPath(outputPath)}");
Console.WriteLine();

if (clearCache)
{
    provider.GetRequiredService<CacheService>().Clear();
    Console.WriteLine("Cache cleared.");
    Console.WriteLine();
}

// ── Run ─────────────────────────────────────────────────────────────────────

var scanner  = provider.GetRequiredService<ScannerService>();
var exporter = provider.GetRequiredService<ResultsExporter>();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine("\nCancellation requested — finishing current request, saving cache...");
    cts.Cancel();
};

var progress = new Progress<ScanProgress>(p =>
{
    var icon = p.LastResult.SystemType switch
    {
        AchievementSystemType.EventBased   => "🔴",
        AchievementSystemType.TitleManaged => "🟢",
        _                                  => "⚪"
    };
    var strategyTag = p.Strategy == "bulk" ? "[B]" : "[S]";
    var pct = (int)((p.Current / (double)p.Total) * 100);

    Console.Write($"\r[{pct,3}%] ({p.Current}/{p.Total}) {strategyTag} {icon} {p.LastResult.Name,-42} slots: {p.RemainingSlots}");
});

try
{
    var results = await scanner.RunAsync(progress, cts.Token);

    Console.WriteLine();
    Console.WriteLine();
    Console.WriteLine($"Scan complete — {results.Count} games classified.");

    var eventBased = results.Count(r => r.SystemType == AchievementSystemType.EventBased);
    var working = results.Count(r => r.SystemType == AchievementSystemType.TitleManaged);
    var unknown = results.Count(r => r.SystemType == AchievementSystemType.Unknown);

    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"  🔴 Event-based (may delay): {eventBased}");
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine($"  🟢 Title-managed (working): {working}");
    Console.ForegroundColor = ConsoleColor.Gray;
    Console.WriteLine($"  ⚪ Unknown:                 {unknown}");
    Console.ResetColor();

    await exporter.ExportAsync(results, outputPath);
}
catch (OperationCanceledException)
{
    Console.WriteLine("\nScan cancelled — progress saved to cache, run again to resume.");
}

return 0;
