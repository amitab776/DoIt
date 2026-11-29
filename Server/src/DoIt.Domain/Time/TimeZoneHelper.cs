using DoIt.Domain.Exceptions;

namespace DoIt.Domain.Time;

public static class TimeZoneHelper
{
    public static TimeZoneInfo ResolveTimeZone(string? ianaOrWindowsId)
    {
        if (string.IsNullOrWhiteSpace(ianaOrWindowsId))
        {
            return TimeZoneInfo.Utc;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(ianaOrWindowsId.Trim(), out var tz))
        {
            return tz;
        }

        throw new ValidationDomainException($"Unknown timezone '{ianaOrWindowsId}'.");
    }

    public static DateOnly GetLocalToday(TimeProvider timeProvider, TimeZoneInfo tz)
    {
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), tz);
        return DateOnly.FromDateTime(localNow.DateTime);
    }

    public static TimeOnly GetLocalTime(TimeProvider timeProvider, TimeZoneInfo tz)
    {
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), tz);
        return TimeOnly.FromDateTime(localNow.DateTime);
    }

    /// <summary>
    /// Converts a wall-clock local date + time in the target timezone to UTC,
    /// safely resolving DST spring-forward gaps and fall-back overlaps.
    /// </summary>
    public static DateTimeOffset ToUtcInstant(DateOnly date, TimeOnly time, TimeZoneInfo tz)
    {
        var unspecified = date.ToDateTime(time, DateTimeKind.Unspecified);

        // If wall-clock time falls inside a DST spring-forward gap (e.g., 02:30 when 02:00->03:00),
        // advance minute-by-minute to the first valid local instant (03:00).
        while (tz.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddMinutes(1);
        }

        if (tz.IsAmbiguousTime(unspecified))
        {
            // During DST fall-back overlap, choose the earlier (larger UTC offset) occurrence.
            var offset = tz.GetAmbiguousTimeOffsets(unspecified).Max();
            return new DateTimeOffset(unspecified, offset).ToUniversalTime();
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, tz);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }
}
