using DoIt.Domain;
using DoIt.Domain.Entities;
using DoIt.Domain.Recurrence;
using DoIt.Domain.Time;
using DoIt.Domain.ValueObjects;
using FluentAssertions;

namespace DoIt.UnitTests;

public sealed class RecurrenceAndTimeTests
{
    private readonly RecurrenceCalculator _calculator = RecurrenceCalculator.CreateDefault();

    [Fact]
    public void MonthlyAnchor31_PreservesAnchorAcrossShortMonthsAndLeapYear()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Monthly, interval: 1, anchorDay: 31, mode: RecurrenceMode.FixedSchedule);
        var tz = TimeZoneInfo.Utc;

        var feb = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2024, 1, 31), null, "UTC"), new DateOnly(2024, 1, 31), tz);
        feb.DueDate.Should().Be(new DateOnly(2024, 2, 29)); // 2024 leap year

        var mar = _calculator.ComputeNextOccurrence(rule, feb, new DateOnly(2024, 2, 29), tz);
        mar.DueDate.Should().Be(new DateOnly(2024, 3, 31)); // Restored to 31!

        var febNonLeap = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2025, 1, 31), null, "UTC"), new DateOnly(2025, 1, 31), tz);
        febNonLeap.DueDate.Should().Be(new DateOnly(2025, 2, 28));
    }

    [Fact]
    public void YearlyFeb29_ClampsInNonLeapYearsAndRestoresOnLeapYear()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Yearly, interval: 1, anchorMonth: 2, anchorDay: 29, mode: RecurrenceMode.FixedSchedule);
        var tz = TimeZoneInfo.Utc;

        var y2025 = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2024, 2, 29), null, "UTC"), new DateOnly(2024, 2, 29), tz);
        y2025.DueDate.Should().Be(new DateOnly(2025, 2, 28));

        var y2028 = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2027, 2, 28), null, "UTC"), new DateOnly(2027, 2, 28), tz);
        y2028.DueDate.Should().Be(new DateOnly(2028, 2, 29));
    }

    [Fact]
    public void WeeklyEvery2WeeksOnMonWed_StepsCorrectlyWithinAndAcrossYearBoundary()
    {
        var rule = new RecurrenceRule(
            RecurrenceFrequency.Weekly,
            interval: 2,
            daysOfWeek: [DayOfWeek.Monday, DayOfWeek.Wednesday],
            mode: RecurrenceMode.FixedSchedule);
        var tz = TimeZoneInfo.Utc;

        // Mon Dec 28, 2026 -> Wed Dec 30, 2026 (same week)
        var wed = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2026, 12, 28), null, "UTC"), new DateOnly(2026, 12, 28), tz);
        wed.DueDate.Should().Be(new DateOnly(2026, 12, 30));

        // Wed Dec 30, 2026 -> jumps 2 weeks to Mon Jan 11, 2027
        var nextMon = _calculator.ComputeNextOccurrence(rule, wed, new DateOnly(2026, 12, 30), tz);
        nextMon.DueDate.Should().Be(new DateOnly(2027, 1, 11));
    }

    [Fact]
    public void OverdueRelativeDaily_AdvancesFromCompletionDateInsteadOfForcingCatchup()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Daily, interval: 3, mode: RecurrenceMode.FromCompletion);
        var tz = TimeZoneInfo.Utc;

        // Task was due Nov 10, completed Nov 29 -> next due Dec 2
        var next = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2026, 11, 10), new TimeOnly(9, 0), "UTC"), new DateOnly(2026, 11, 29), tz);
        next.DueDate.Should().Be(new DateOnly(2026, 12, 2));
        next.DueTime.Should().Be(new TimeOnly(9, 0));
    }

    [Fact]
    public void OverdueFixedMonthly_SkipsMissedCyclesToNextFutureOccurrence()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Monthly, interval: 1, anchorDay: 5, mode: RecurrenceMode.FixedSchedule);
        var tz = TimeZoneInfo.Utc;

        // Was due Aug 5, completed Nov 29 -> next future is Dec 5
        var next = _calculator.ComputeNextOccurrence(rule, new LocalSchedule(new DateOnly(2026, 8, 5), null, "UTC"), new DateOnly(2026, 11, 29), tz);
        next.DueDate.Should().Be(new DateOnly(2026, 12, 5));
    }

    [Fact]
    public void DstSpringForwardAndFallBack_PreserveWallClockTimeAndConvertSafely()
    {
        var nyTz = TimeZoneHelper.ResolveTimeZone("America/New_York");
        var rule = new RecurrenceRule(RecurrenceFrequency.Daily, interval: 1, mode: RecurrenceMode.FixedSchedule);

        // 2026-03-08 is US DST spring-forward (02:00 -> 03:00). Wall clock 09:00 moves from UTC-5 to UTC-4.
        var march7 = new LocalSchedule(new DateOnly(2026, 3, 7), new TimeOnly(9, 0), "America/New_York");
        march7.ComputeDueAtUtc().Should().Be(DateTimeOffset.Parse("2026-03-07T14:00:00Z"));

        var march8 = _calculator.ComputeNextOccurrence(rule, march7, new DateOnly(2026, 3, 7), nyTz);
        march8.DueDate.Should().Be(new DateOnly(2026, 3, 8));
        march8.DueTime.Should().Be(new TimeOnly(9, 0));
        march8.ComputeDueAtUtc().Should().Be(DateTimeOffset.Parse("2026-03-08T13:00:00Z"));

        // Invalid time 02:30 on 2026-03-08 safely shifts to 03:00 EDT (07:00Z) without throwing.
        var gapUtc = TimeZoneHelper.ToUtcInstant(new DateOnly(2026, 3, 8), new TimeOnly(2, 30), nyTz);
        gapUtc.Should().Be(DateTimeOffset.Parse("2026-03-08T07:00:00Z"));

        // 2026-11-01 is US DST fall-back (01:30 occurs twice). Picks earlier EDT (-04:00 -> 05:30Z).
        var overlapUtc = TimeZoneHelper.ToUtcInstant(new DateOnly(2026, 11, 1), new TimeOnly(1, 30), nyTz);
        overlapUtc.Should().Be(DateTimeOffset.Parse("2026-11-01T05:30:00Z"));
    }

    [Fact]
    public void CompleteRecurringTask_UpdatesNextScheduleAndKeepsStatusActive()
    {
        var task = new TaskItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Water plants",
            null,
            Priority.P3,
            new DateOnly(2026, 11, 29),
            new TimeOnly(8, 0),
            "UTC",
            new RecurrenceRule(RecurrenceFrequency.Daily, 2, mode: RecurrenceMode.FromCompletion),
            DateTimeOffset.Parse("2026-11-29T07:00:00Z"));

        task.Complete(new DateOnly(2026, 11, 29), _calculator, DateTimeOffset.Parse("2026-11-29T09:00:00Z"));

        task.Status.Should().Be(TaskItemStatus.Active);
        task.DueDate.Should().Be(new DateOnly(2026, 12, 1));
        task.DueTime.Should().Be(new TimeOnly(8, 0));
        task.CompletedAtUtc.Should().BeNull();
    }

    [Fact]
    public void RescheduleAndReopen_UpdateScheduleAndStatusCleanly()
    {
        var now = DateTimeOffset.Parse("2026-12-18T10:00:00Z");
        var task = new TaskItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "File taxes",
            null,
            Priority.P2,
            new DateOnly(2026, 12, 18),
            new TimeOnly(15, 0),
            "Asia/Kolkata",
            null,
            now);

        task.Reschedule(new DateOnly(2026, 12, 19), task.DueTime, "Asia/Kolkata", now.AddMinutes(5));
        task.DueDate.Should().Be(new DateOnly(2026, 12, 19));
        task.DueTime.Should().Be(new TimeOnly(15, 0));

        task.Complete(new DateOnly(2026, 12, 19), _calculator, now.AddMinutes(10));
        task.Status.Should().Be(TaskItemStatus.Completed);

        task.Reopen(now.AddMinutes(15));
        task.Status.Should().Be(TaskItemStatus.Active);
        task.CompletedAtUtc.Should().BeNull();
    }
}
