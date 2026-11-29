using DoIt.Domain.Exceptions;
using DoIt.Domain.ValueObjects;

namespace DoIt.Domain.Recurrence;

public sealed class DailyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Daily;

    public DateOnly CalculateNextDate(RecurrenceRule rule, DateOnly baseDate)
        => baseDate.AddDays(rule.Interval);
}

public sealed class WeeklyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Weekly;

    public DateOnly CalculateNextDate(RecurrenceRule rule, DateOnly baseDate)
    {
        if (rule.DaysOfWeek.Count == 0)
        {
            return baseDate.AddDays(7 * rule.Interval);
        }

        var orderedDays = rule.DaysOfWeek
            .Distinct()
            .OrderBy(IsoDayIndex)
            .ToArray();

        var currentIso = IsoDayIndex(baseDate.DayOfWeek);

        foreach (var day in orderedDays)
        {
            var targetIso = IsoDayIndex(day);
            if (targetIso > currentIso)
            {
                return baseDate.AddDays(targetIso - currentIso);
            }
        }

        // Wrap to the Monday of the week `Interval` weeks ahead, then pick earliest configured day.
        var currentWeekMonday = baseDate.AddDays(-currentIso);
        var nextCycleMonday = currentWeekMonday.AddDays(7 * rule.Interval);
        return nextCycleMonday.AddDays(IsoDayIndex(orderedDays[0]));
    }

    private static int IsoDayIndex(DayOfWeek day) => ((int)day + 6) % 7;
}

public sealed class MonthlyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Monthly;

    public DateOnly CalculateNextDate(RecurrenceRule rule, DateOnly baseDate)
    {
        var totalMonths = (baseDate.Year * 12 + (baseDate.Month - 1)) + rule.Interval;
        var targetYear = totalMonths / 12;
        var targetMonth = (totalMonths % 12) + 1;
        var daysInTargetMonth = DateTime.DaysInMonth(targetYear, targetMonth);

        var targetDay = rule.IsLastDayOfMonth
            ? daysInTargetMonth
            : Math.Min(rule.AnchorDay ?? baseDate.Day, daysInTargetMonth);

        return new DateOnly(targetYear, targetMonth, targetDay);
    }
}

public sealed class YearlyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Yearly;

    public DateOnly CalculateNextDate(RecurrenceRule rule, DateOnly baseDate)
    {
        var targetYear = baseDate.Year + rule.Interval;
        var targetMonth = rule.AnchorMonth ?? baseDate.Month;
        var anchorDay = rule.AnchorDay ?? baseDate.Day;
        var daysInTargetMonth = DateTime.DaysInMonth(targetYear, targetMonth);
        var targetDay = Math.Min(anchorDay, daysInTargetMonth);

        return new DateOnly(targetYear, targetMonth, targetDay);
    }
}

public sealed class RecurrenceCalculator(IEnumerable<IRecurrenceStrategy> strategies) : IRecurrenceCalculator
{
    private readonly IReadOnlyDictionary<RecurrenceFrequency, IRecurrenceStrategy> _strategies =
        strategies.ToDictionary(s => s.Frequency);

    public static RecurrenceCalculator CreateDefault() => new(
    [
        new DailyRecurrenceStrategy(),
        new WeeklyRecurrenceStrategy(),
        new MonthlyRecurrenceStrategy(),
        new YearlyRecurrenceStrategy()
    ]);

    public LocalSchedule ComputeNextOccurrence(
        RecurrenceRule rule,
        LocalSchedule currentSchedule,
        DateOnly localToday,
        TimeZoneInfo timeZone)
    {
        if (!_strategies.TryGetValue(rule.Frequency, out var strategy))
        {
            throw new ValidationDomainException($"Unsupported recurrence frequency '{rule.Frequency}'.");
        }

        DateOnly nextDate;
        if (rule.Mode == RecurrenceMode.FromCompletion)
        {
            var seedDate = currentSchedule.DueDate > localToday ? currentSchedule.DueDate : localToday;
            nextDate = strategy.CalculateNextDate(rule, seedDate);
        }
        else
        {
            nextDate = strategy.CalculateNextDate(rule, currentSchedule.DueDate);
            var guard = 0;
            while (nextDate <= localToday && guard++ < 10_000)
            {
                nextDate = strategy.CalculateNextDate(rule, nextDate);
            }
        }

        return new LocalSchedule(nextDate, currentSchedule.DueTime, timeZone.Id);
    }
}
