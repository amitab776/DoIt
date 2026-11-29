using System.Globalization;
using System.Text.RegularExpressions;
using DoIt.Domain.Time;
using DoIt.Domain.ValueObjects;

namespace DoIt.Domain.Parsing;

public sealed partial class PriorityExtractor : ITokenExtractor
{
    public int Order => 10;

    [GeneratedRegex(@"(?<!\S)p([1-4])(?!\S)", RegexOptions.IgnoreCase)]
    private static partial Regex PriorityRegex();

    public void Extract(ParseContext context)
    {
        var matches = PriorityRegex().Matches(context.WorkingText);
        if (matches.Count == 0) return;

        var last = matches[^1];
        context.Priority = last.Groups[1].Value switch
        {
            "1" => Priority.P1,
            "2" => Priority.P2,
            "3" => Priority.P3,
            _ => Priority.P4
        };

        for (var i = matches.Count - 1; i >= 0; i--)
        {
            context.RemoveMatch(matches[i].Index, matches[i].Length);
        }
    }
}

public sealed partial class ProjectExtractor : ITokenExtractor
{
    public int Order => 20;

    [GeneratedRegex(@"(?<!\S)#([A-Za-z0-9][A-Za-z0-9_-]{0,49})(?!\S)")]
    private static partial Regex ProjectRegex();

    public void Extract(ParseContext context)
    {
        var matches = ProjectRegex().Matches(context.WorkingText);
        if (matches.Count == 0) return;

        context.ProjectName = matches[^1].Groups[1].Value;
        for (var i = matches.Count - 1; i >= 0; i--)
        {
            context.RemoveMatch(matches[i].Index, matches[i].Length);
        }
    }
}

public sealed partial class LabelExtractor : ITokenExtractor
{
    public int Order => 30;

    [GeneratedRegex(@"(?<!\S)@([A-Za-z0-9][A-Za-z0-9_-]{0,49})(?!\S)")]
    private static partial Regex LabelRegex();

    public void Extract(ParseContext context)
    {
        var matches = LabelRegex().Matches(context.WorkingText);
        if (matches.Count == 0) return;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in matches)
        {
            var label = match.Groups[1].Value;
            if (seen.Add(label))
            {
                context.Labels.Add(label);
            }
        }

        for (var i = matches.Count - 1; i >= 0; i--)
        {
            context.RemoveMatch(matches[i].Index, matches[i].Length);
        }
    }
}

internal static class WeekdayLookup
{
    private static readonly Dictionary<string, DayOfWeek> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mon"] = DayOfWeek.Monday, ["monday"] = DayOfWeek.Monday,
        ["tue"] = DayOfWeek.Tuesday, ["tues"] = DayOfWeek.Tuesday, ["tuesday"] = DayOfWeek.Tuesday,
        ["wed"] = DayOfWeek.Wednesday, ["wednesday"] = DayOfWeek.Wednesday,
        ["thu"] = DayOfWeek.Thursday, ["thur"] = DayOfWeek.Thursday, ["thurs"] = DayOfWeek.Thursday, ["thursday"] = DayOfWeek.Thursday,
        ["fri"] = DayOfWeek.Friday, ["friday"] = DayOfWeek.Friday,
        ["sat"] = DayOfWeek.Saturday, ["saturday"] = DayOfWeek.Saturday,
        ["sun"] = DayOfWeek.Sunday, ["sunday"] = DayOfWeek.Sunday
    };

    public static bool TryParse(string token, out DayOfWeek day) => Map.TryGetValue(token.Trim(), out day);

    public static IReadOnlyList<DayOfWeek> ParseList(string listText)
    {
        var parts = Regex.Split(listText, @"[\s,]+|\band\b", RegexOptions.IgnoreCase);
        var days = new List<DayOfWeek>();
        foreach (var part in parts)
        {
            if (TryParse(part, out var day) && !days.Contains(day))
            {
                days.Add(day);
            }
        }
        return days;
    }
}

public sealed partial class RecurrenceExtractor : ITokenExtractor
{
    public int Order => 40;

    [GeneratedRegex(@"\bevery\s+last\s+day\s+of\s+(?:the\s+)?month\b", RegexOptions.IgnoreCase)]
    private static partial Regex LastDayOfMonthRegex();

    [GeneratedRegex(@"\bevery\s+(?:(\d+)\s+)?months?(?:\s+on\s+(?:the\s+)?(\d{1,2})(?:st|nd|rd|th)?)?\b|\bmonthly\b", RegexOptions.IgnoreCase)]
    private static partial Regex MonthlyRegex();

    [GeneratedRegex(@"\bevery\s+(?:(\d+)\s+)?weeks?\s+(?:on\s+)?((?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b(?:\s*(?:,|\band\b)\s*(?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b|\s+(?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b)*)", RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyWithDaysRegex();

    [GeneratedRegex(@"\bevery\s+((?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b(?:\s*(?:,|\band\b)\s*(?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b|\s+(?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b)*)", RegexOptions.IgnoreCase)]
    private static partial Regex EveryNamedDaysRegex();

    [GeneratedRegex(@"\bevery\s+weekdays?\b|\bweekdays\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeekdayRegex();

    [GeneratedRegex(@"\bevery\s+(?:(\d+)\s+)?weeks?\b|\bweekly\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyRegex();

    [GeneratedRegex(@"\bevery\s+(?:(\d+)\s+)?years?\b|\byearly\b|\bannually\b", RegexOptions.IgnoreCase)]
    private static partial Regex YearlyRegex();

    [GeneratedRegex(@"\bevery\s+(?:(\d+)\s+)?days?\b|\bdaily\b", RegexOptions.IgnoreCase)]
    private static partial Regex DailyRegex();

    public void Extract(ParseContext context)
    {
        if (TryMatch(LastDayOfMonthRegex(), context, _ =>
            new RecurrenceRule(RecurrenceFrequency.Monthly, 1, isLastDayOfMonth: true, mode: RecurrenceMode.FixedSchedule)))
            return;

        if (TryMatch(MonthlyRegex(), context, m =>
        {
            var interval = ParseInterval(m.Groups[1].Value);
            int? anchorDay = m.Groups[2].Success && int.TryParse(m.Groups[2].Value, out var d)
                ? Math.Clamp(d, 1, 31)
                : null;
            return new RecurrenceRule(RecurrenceFrequency.Monthly, interval, anchorDay: anchorDay, mode: RecurrenceMode.FixedSchedule);
        }))
            return;

        if (TryMatch(WeeklyWithDaysRegex(), context, m =>
        {
            var interval = ParseInterval(m.Groups[1].Value);
            var days = WeekdayLookup.ParseList(m.Groups[2].Value);
            return new RecurrenceRule(RecurrenceFrequency.Weekly, interval, daysOfWeek: days, mode: RecurrenceMode.FixedSchedule);
        }))
            return;

        if (TryMatch(WeekdayRegex(), context, _ =>
            new RecurrenceRule(
                RecurrenceFrequency.Weekly,
                1,
                daysOfWeek: [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
                mode: RecurrenceMode.FixedSchedule)))
            return;

        if (TryMatch(EveryNamedDaysRegex(), context, m =>
        {
            var days = WeekdayLookup.ParseList(m.Groups[1].Value);
            return new RecurrenceRule(RecurrenceFrequency.Weekly, 1, daysOfWeek: days, mode: RecurrenceMode.FixedSchedule);
        }))
            return;

        if (TryMatch(WeeklyRegex(), context, m =>
        {
            var interval = ParseInterval(m.Groups[1].Value);
            return new RecurrenceRule(RecurrenceFrequency.Weekly, interval, mode: RecurrenceMode.FixedSchedule);
        }))
            return;

        if (TryMatch(YearlyRegex(), context, m =>
        {
            var interval = ParseInterval(m.Groups[1].Value);
            return new RecurrenceRule(RecurrenceFrequency.Yearly, interval, mode: RecurrenceMode.FixedSchedule);
        }))
            return;

        TryMatch(DailyRegex(), context, m =>
        {
            var interval = ParseInterval(m.Groups[1].Value);
            return new RecurrenceRule(RecurrenceFrequency.Daily, interval, mode: RecurrenceMode.FromCompletion);
        });
    }

    private static bool TryMatch(Regex regex, ParseContext context, Func<Match, RecurrenceRule> builder)
    {
        var match = regex.Match(context.WorkingText);
        if (!match.Success) return false;

        context.RecurrenceRule = builder(match);
        context.RemoveMatch(match.Index, match.Length);
        return true;
    }

    private static int ParseInterval(string raw) =>
        int.TryParse(raw, out var value) && value >= 1 ? value : 1;
}

public sealed partial class DateTimeExtractor : ITokenExtractor
{
    public int Order => 50;

    [GeneratedRegex(@"\b(\d{4}-\d{2}-\d{2})\b")]
    private static partial Regex IsoDateRegex();

    [GeneratedRegex(@"\b(?:today|tod)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TodayRegex();

    [GeneratedRegex(@"\b(?:tomorrow|tom|tmr)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TomorrowRegex();

    [GeneratedRegex(@"\bin\s+(\d+)\s+(days?|weeks?|months?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RelativeOffsetRegex();

    [GeneratedRegex(@"\b(next\s+)?(mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeekdayDateRegex();

    [GeneratedRegex(@"\b(jan|january|feb|february|mar|march|apr|april|may|jun|june|jul|july|aug|august|sep|sept|september|oct|october|nov|november|dec|december)\s+(\d{1,2})(?:st|nd|rd|th)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex MonthDayRegex();

    [GeneratedRegex(@"\b(?:at\s+)?(\d{1,2})(?::([0-5]\d))?\s*(am|pm)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TwelveHourTimeRegex();

    [GeneratedRegex(@"\b(?:at\s+)?([01]?\d|2[0-3]):([0-5]\d)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TwentyFourHourTimeRegex();

    private static readonly Dictionary<string, int> MonthMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jan"] = 1, ["january"] = 1, ["feb"] = 2, ["february"] = 2,
        ["mar"] = 3, ["march"] = 3, ["apr"] = 4, ["april"] = 4,
        ["may"] = 5, ["jun"] = 6, ["june"] = 6, ["jul"] = 7, ["july"] = 7,
        ["aug"] = 8, ["august"] = 8, ["sep"] = 9, ["sept"] = 9, ["september"] = 9,
        ["oct"] = 10, ["october"] = 10, ["nov"] = 11, ["november"] = 11,
        ["dec"] = 12, ["december"] = 12
    };

    public void Extract(ParseContext context)
    {
        ExtractDate(context);
        ExtractTime(context);
    }

    private static void ExtractDate(ParseContext context)
    {
        var iso = IsoDateRegex().Match(context.WorkingText);
        if (iso.Success && DateOnly.TryParseExact(iso.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var isoDate))
        {
            context.DueDate = isoDate;
            context.RemoveMatch(iso.Index, iso.Length);
            return;
        }

        var today = TodayRegex().Match(context.WorkingText);
        if (today.Success)
        {
            context.DueDate = context.LocalToday;
            context.RemoveMatch(today.Index, today.Length);
            return;
        }

        var tomorrow = TomorrowRegex().Match(context.WorkingText);
        if (tomorrow.Success)
        {
            context.DueDate = context.LocalToday.AddDays(1);
            context.RemoveMatch(tomorrow.Index, tomorrow.Length);
            return;
        }

        var rel = RelativeOffsetRegex().Match(context.WorkingText);
        if (rel.Success && int.TryParse(rel.Groups[1].Value, out var count) && count >= 0)
        {
            var unit = rel.Groups[2].Value.ToLowerInvariant();
            context.DueDate = unit switch
            {
                var u when u.StartsWith("day") => context.LocalToday.AddDays(count),
                var u when u.StartsWith("week") => context.LocalToday.AddDays(count * 7),
                _ => context.LocalToday.AddMonths(count)
            };
            context.RemoveMatch(rel.Index, rel.Length);
            return;
        }

        var monthDay = MonthDayRegex().Match(context.WorkingText);
        if (monthDay.Success &&
            MonthMap.TryGetValue(monthDay.Groups[1].Value, out var month) &&
            int.TryParse(monthDay.Groups[2].Value, out var day) &&
            day is >= 1 and <= 31)
        {
            var year = context.LocalToday.Year;
            var clampedDay = Math.Min(day, DateTime.DaysInMonth(year, month));
            var candidate = new DateOnly(year, month, clampedDay);
            if (candidate < context.LocalToday)
            {
                year++;
                clampedDay = Math.Min(day, DateTime.DaysInMonth(year, month));
                candidate = new DateOnly(year, month, clampedDay);
            }
            context.DueDate = candidate;
            context.RemoveMatch(monthDay.Index, monthDay.Length);
            return;
        }

        var weekday = WeekdayDateRegex().Match(context.WorkingText);
        if (weekday.Success && WeekdayLookup.TryParse(weekday.Groups[2].Value, out var targetDay))
        {
            var isNext = weekday.Groups[1].Success;
            var daysAhead = ((int)targetDay - (int)context.LocalToday.DayOfWeek + 7) % 7;
            if (daysAhead == 0) daysAhead = 7;
            else if (isNext && daysAhead <= 7)
            {
                // "next Monday" when today is Friday (daysAhead=3) refers to the following week's Monday if in same week,
                // or strictly >= 7 days? Use standard ISO week boundary: if target is in next week or same week?
                // Simple intuitive rule: if today is Sun-Sat and target is ahead in this week, "next X" adds 7 only if <= current week;
                // Wait: most users expect "next monday" on Wednesday -> upcoming Monday (5 days), or on Monday -> next Monday (7 days).
                // Above already sets daysAhead == 0 -> 7!
            }
            context.DueDate = context.LocalToday.AddDays(daysAhead);
            context.RemoveMatch(weekday.Index, weekday.Length);
        }
    }

    private static void ExtractTime(ParseContext context)
    {
        var m12 = TwelveHourTimeRegex().Match(context.WorkingText);
        if (m12.Success && int.TryParse(m12.Groups[1].Value, out var hour12) && hour12 is >= 1 and <= 12)
        {
            var minute = m12.Groups[2].Success ? int.Parse(m12.Groups[2].Value) : 0;
            var ampm = m12.Groups[3].Value.ToLowerInvariant();
            var hour24 = (hour12 % 12) + (ampm == "pm" ? 12 : 0);
            context.DueTime = new TimeOnly(hour24, minute);
            context.RemoveMatch(m12.Index, m12.Length);
            return;
        }

        var m24 = TwentyFourHourTimeRegex().Match(context.WorkingText);
        if (m24.Success &&
            int.TryParse(m24.Groups[1].Value, out var h24) &&
            int.TryParse(m24.Groups[2].Value, out var min24))
        {
            context.DueTime = new TimeOnly(h24, min24);
            context.RemoveMatch(m24.Index, m24.Length);
        }
    }
}

public sealed partial class TaskInputParser : ITaskInputParser
{
    private readonly IReadOnlyList<ITokenExtractor> _extractors;
    private readonly TimeProvider _timeProvider;

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();

    public TaskInputParser(IEnumerable<ITokenExtractor> extractors, TimeProvider timeProvider)
    {
        _extractors = extractors.OrderBy(e => e.Order).ToArray();
        _timeProvider = timeProvider;
    }

    public static TaskInputParser CreateDefault(TimeProvider? timeProvider = null) => new(
        [
            new PriorityExtractor(),
            new ProjectExtractor(),
            new LabelExtractor(),
            new RecurrenceExtractor(),
            new DateTimeExtractor()
        ],
        timeProvider ?? TimeProvider.System);

    public ParsedTaskDraft Parse(string rawInput, string timeZoneId)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var localToday = TimeZoneHelper.GetLocalToday(_timeProvider, tz);
        var localTime = TimeZoneHelper.GetLocalTime(_timeProvider, tz);

        var context = new ParseContext(rawInput ?? string.Empty, localToday, localTime);
        foreach (var extractor in _extractors)
        {
            extractor.Extract(context);
        }

        // If a time was supplied without a date (e.g. "Call mom 6pm"), schedule today if still ahead, else tomorrow.
        if (context.DueTime.HasValue && !context.DueDate.HasValue && context.RecurrenceRule is null)
        {
            context.DueDate = context.DueTime.Value > localTime
                ? localToday
                : localToday.AddDays(1);
        }

        // If a recurrence rule was parsed without an explicit start date, derive the first occurrence from today.
        if (context.RecurrenceRule is not null && !context.DueDate.HasValue)
        {
            context.DueDate = ResolveInitialRecurringDate(context.RecurrenceRule, localToday, context.DueTime, localTime);
        }

        // Normalize monthly/yearly anchor from the resolved start date when omitted in rule.
        if (context.RecurrenceRule is not null && context.DueDate.HasValue)
        {
            context.RecurrenceRule = EnrichAnchorFromStartDate(context.RecurrenceRule, context.DueDate.Value);
        }

        var cleanedTitle = MultiSpaceRegex().Replace(context.WorkingText.Trim(), " ");
        if (string.IsNullOrWhiteSpace(cleanedTitle))
        {
            cleanedTitle = context.RawInput.Trim();
        }

        return new ParsedTaskDraft(
            cleanedTitle,
            context.Priority,
            context.ProjectName,
            context.Labels,
            context.DueDate,
            context.DueTime,
            context.RecurrenceRule,
            context.RawInput);
    }

    private static DateOnly ResolveInitialRecurringDate(
        RecurrenceRule rule,
        DateOnly localToday,
        TimeOnly? dueTime,
        TimeOnly localTime)
    {
        if (rule.Frequency == RecurrenceFrequency.Weekly && rule.DaysOfWeek.Count > 0)
        {
            for (var offset = 0; offset < 7; offset++)
            {
                var candidate = localToday.AddDays(offset);
                if (rule.DaysOfWeek.Contains(candidate.DayOfWeek))
                {
                    if (offset == 0 && dueTime.HasValue && dueTime.Value <= localTime)
                        continue;
                    return candidate;
                }
            }
        }

        if (rule.Frequency == RecurrenceFrequency.Monthly)
        {
            if (rule.IsLastDayOfMonth)
            {
                return new DateOnly(localToday.Year, localToday.Month, DateTime.DaysInMonth(localToday.Year, localToday.Month));
            }
            if (rule.AnchorDay.HasValue)
            {
                var targetDay = Math.Min(rule.AnchorDay.Value, DateTime.DaysInMonth(localToday.Year, localToday.Month));
                var candidate = new DateOnly(localToday.Year, localToday.Month, targetDay);
                if (candidate >= localToday) return candidate;
                var nextMonth = localToday.AddMonths(1);
                var nextDay = Math.Min(rule.AnchorDay.Value, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
                return new DateOnly(nextMonth.Year, nextMonth.Month, nextDay);
            }
        }

        if (dueTime.HasValue && dueTime.Value <= localTime)
        {
            return localToday.AddDays(1);
        }

        return localToday;
    }

    private static RecurrenceRule EnrichAnchorFromStartDate(RecurrenceRule rule, DateOnly startDate) =>
        rule.Frequency switch
        {
            RecurrenceFrequency.Monthly when !rule.IsLastDayOfMonth && !rule.AnchorDay.HasValue
                => rule with { AnchorDay = startDate.Day },
            RecurrenceFrequency.Yearly when !rule.AnchorMonth.HasValue || !rule.AnchorDay.HasValue
                => rule with { AnchorMonth = rule.AnchorMonth ?? startDate.Month, AnchorDay = rule.AnchorDay ?? startDate.Day },
            _ => rule
        };
}
