using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Services.Recap;

// Everything a recap card needs about the request, built once per page load.
// Comparison is null when there's no fair earlier period; Summary covers the whole range.
public sealed record RecapContext(
    Guid UserId,
    TimeZoneInfo TimeZone,
    DateTime NowUtc,
    RangeSelection Range,
    DateTime? FirstPlayUtc,
    ComparisonPeriod? Comparison,
    StatsSummary Summary);
