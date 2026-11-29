using System.Text.Json.Serialization;
using DoIt.Domain.Time;

namespace DoIt.Domain.ValueObjects;

public sealed record RecurrenceRule
{
    public RecurrenceFrequency Frequency { get; init; }
    public int Interval { get; init; } = 1;
    public IReadOnlyList<DayOfWeek> DaysOfWeek { get; init; } = [];
    public int? AnchorDay { get; init; }
    public bool IsLastDayOfMonth { get; init; }
    public int? AnchorMonth { get; init; }
    public RecurrenceMode Mode { get; init; } = RecurrenceMode.FixedSchedule;

    [JsonConstructor]
    public RecurrenceRule() { }

    public RecurrenceRule(
        RecurrenceFrequency frequency,
        int interval = 1,
        IReadOnlyList<DayOfWeek>? daysOfWeek = null,
        int? anchorDay = null,
        bool isLastDayOfMonth = false,
        int? anchorMonth = null,
        RecurrenceMode mode = RecurrenceMode.FixedSchedule)
    {
        if (interval < 1)
            throw new ArgumentOutOfRangeException(nameof(interval), "Interval must be at least 1.");

        Frequency = frequency;
        Interval = interval;
        DaysOfWeek = daysOfWeek ?? [];
        AnchorDay = anchorDay;
        IsLastDayOfMonth = isLastDayOfMonth;
        AnchorMonth = anchorMonth;
        Mode = mode;
    }
}

public sealed record LocalSchedule(DateOnly DueDate, TimeOnly? DueTime, string TimeZoneId)
{
    public bool HasTime => DueTime.HasValue;

    public DateTimeOffset? ComputeDueAtUtc()
    {
        if (!DueTime.HasValue)
        {
            return null;
        }

        var tz = TimeZoneHelper.ResolveTimeZone(TimeZoneId);
        return TimeZoneHelper.ToUtcInstant(DueDate, DueTime.Value, tz);
    }
}
