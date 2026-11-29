using DoIt.Domain.ValueObjects;

namespace DoIt.Domain.Parsing;

public sealed record ParsedTaskDraft(
    string Title,
    Priority Priority,
    string? ProjectName,
    IReadOnlyList<string> Labels,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    RecurrenceRule? RecurrenceRule,
    string RawInput)
{
    public bool HasTime => DueDate.HasValue && DueTime.HasValue;
}

public sealed class ParseContext
{
    public string RawInput { get; }
    public string WorkingText { get; set; }
    public DateOnly LocalToday { get; }
    public TimeOnly LocalTime { get; }

    public Priority Priority { get; set; } = Priority.P4;
    public string? ProjectName { get; set; }
    public List<string> Labels { get; } = [];
    public DateOnly? DueDate { get; set; }
    public TimeOnly? DueTime { get; set; }
    public RecurrenceRule? RecurrenceRule { get; set; }

    public ParseContext(string rawInput, DateOnly localToday, TimeOnly localTime)
    {
        RawInput = rawInput;
        WorkingText = rawInput;
        LocalToday = localToday;
        LocalTime = localTime;
    }

    public void RemoveMatch(int index, int length)
    {
        WorkingText = string.Concat(
            WorkingText.AsSpan(0, index),
            " ",
            WorkingText.AsSpan(index + length));
    }
}

public interface ITokenExtractor
{
    int Order { get; }
    void Extract(ParseContext context);
}

public interface ITaskInputParser
{
    ParsedTaskDraft Parse(string rawInput, string timeZoneId);
}
