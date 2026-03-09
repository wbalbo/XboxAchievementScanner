# Xbox Achievement Scanner

A CLI tool that scans your Xbox game library and classifies each title by its achievement system type:

- 🔴 **Event-Based (Stats 2013)** — Achievements on these games may delay to unlock. The game fires telemetry events to Xbox Live servers which track progress and trigger unlocks. Occasionally the telemetry pipeline stalls, requiring workarounds like clearing your MAC address and restarting your console.
- 🟢 **Title-Managed (Stats 2017)** — Works reliably. The game handles all tracking internally and signals Xbox Live directly when an achievement is unlocked.

This tool helps you know **which games to be careful with** before you start playing, so you can plan workarounds in advance if needed.

## Background

Not all games use the same achievement system. While most post-2017 titles use the newer Title-Managed system, some recent games (like EA FC) still use the older Event-Based system regardless of release year — so release date alone isn't a reliable filter.

The scanner automatically skips Xbox 360 titles and Windows-only titles, since those use entirely different systems and aren't affected.

### How classification works

The key signal is in the `requirements` array of each achievement:

| Pattern | Meaning |
|---|---|
| `requirements` has entries with **real UUIDs** | Event-based (Stats 2013) — may delay |
| `requirements` is `null`, empty `[]`, or only zero UUIDs (`00000000-...`) | Title-managed (Stats 2017) — reliable |

> **Note:** Unlocked achievements may have their requirements cleared to `[]` regardless of system type, so the scanner prioritises `NotStarted` / `InProgress` achievements when classifying.

## Requirements

- .NET 8 SDK or later
- An [OpenXBL](https://xbl.io) account with an API token (free tier: 150 requests/hour)

## Setup

1. Clone the repository
2. Add your API token to `appsettings.json`:

```json
{
  "OpenXbl": {
    "ApiToken": "YOUR_TOKEN_HERE",
    "BaseUrl": "https://xbl.io/",
    "RequestsPerHour": 150
  },
  "Scanner": {
    "OutputPath": "results",
    "BatchSize": 10,
    "ClearCache": false
  }
}
```

Or pass it without editing any file:

```bash
# Environment variable
OPENXBL__APITOKEN=your-token dotnet run

# Command line
dotnet run -- --OpenXbl:ApiToken=your-token
```

## Usage

```bash
cd XboxAchievementScanner
dotnet run
```

The tool will:
1. Fetch all titles from your Xbox library
2. Filter to XboxOne / XboxSeries titles (automatically skips Xbox 360 and Windows-only)
3. Fetch achievements in batches (bulk endpoint where supported, per-title fallback)
4. Classify each game and show live progress
5. Save results to the `results/` folder

You can cancel at any time with `Ctrl+C` — progress is cached to disk and the next run resumes automatically.

To start a fresh scan: set `"ClearCache": true` in `appsettings.json` or run:
```bash
dotnet run -- --Scanner:ClearCache=true
```

## Output

```
results/
├── full_results.json    — All classified titles
├── event_based.json     — Event-based games (may delay to unlock)
├── title_managed.json   — Title-managed games (reliable)
├── summary.txt          — Human-readable breakdown
└── .cache.json          — Resume cache (auto-managed, safe to delete)
```

## Rate Limiting & Performance

With 150 requests/hour (OpenXBL free tier) and batching of 10 titles per request, a library of ~600 relevant titles (after filtering 360 and Windows-only) needs roughly 60+ bulk requests — well under an hour in ideal conditions, depending on pagination depth per batch.

If you have a paid OpenXBL plan with a higher rate limit, update `RequestsPerHour` in `appsettings.json`. You can also increase `BatchSize` if you find the bulk endpoint handles larger groups reliably.

## Project Structure

```
XboxAchievementScanner/
├── Models/
│   ├── Achievement.cs           # Achievement, requirement, and paging models
│   ├── GameTitle.cs             # Title/game models
│   └── ClassificationResult.cs  # Result with AchievementSystemType enum
├── Services/
│   ├── IOpenXblClient.cs        # HTTP client interface
│   ├── OpenXblClient.cs         # OpenXBL API implementation (bulk + per-title)
│   ├── ClassificationService.cs # Classification logic
│   └── ScannerService.cs        # Orchestration, batching, fallback, progress
├── Infrastructure/
│   ├── RateLimiter.cs           # Sliding window rate limiter
│   └── CacheService.cs          # JSON file cache with atomic writes
├── Output/
│   └── ResultsExporter.cs       # JSON + text output
└── Program.cs                   # Entry point and DI setup
```

## Contributing

PRs welcome. Some ideas for improvement:

- [ ] Filter to only games with incomplete achievements (skip already 100%'d titles)
- [ ] CSV export option
- [ ] Further tuning of `BatchSize` based on API behaviour
- [ ] Investigate if `continuationToken` from bulk responses can be reused across batches
