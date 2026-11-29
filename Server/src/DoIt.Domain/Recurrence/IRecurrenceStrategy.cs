using DoIt.Domain.ValueObjects;

namespace DoIt.Domain.Recurrence;

public interface IRecurrenceStrategy
{
    RecurrenceFrequency Frequency { get; }
    DateOnly CalculateNextDate(RecurrenceRule rule, DateOnly baseDate);
}

public interface IRecurrenceCalculator
{
    LocalSchedule ComputeNextOccurrence(
        RecurrenceRule rule,
        LocalSchedule currentSchedule,
        DateOnly localToday,
        TimeZoneInfo timeZone);
}
