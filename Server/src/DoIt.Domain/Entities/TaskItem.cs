using DoIt.Domain.Exceptions;
using DoIt.Domain.Recurrence;
using DoIt.Domain.Time;
using DoIt.Domain.ValueObjects;

namespace DoIt.Domain.Entities;

public sealed class TaskItem
{
    private readonly List<TaskLabel> _taskLabels = [];

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid? ClientRequestId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public Priority Priority { get; private set; } = Priority.P4;
    public DateOnly? DueDate { get; private set; }
    public TimeOnly? DueTime { get; private set; }
    public bool HasTime { get; private set; }
    public string TimeZoneId { get; private set; } = "UTC";
    public DateTimeOffset? DueAtUtc { get; private set; }
    public RecurrenceRule? RecurrenceRule { get; private set; }
    public TaskItemStatus Status { get; private set; } = TaskItemStatus.Active;
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<TaskLabel> TaskLabels => _taskLabels.AsReadOnly();

    private TaskItem() { }

    public TaskItem(
        Guid id,
        Guid userId,
        Guid projectId,
        string title,
        string? note,
        Priority priority,
        DateOnly? dueDate,
        TimeOnly? dueTime,
        string timeZoneId,
        RecurrenceRule? recurrenceRule,
        DateTimeOffset nowUtc,
        Guid? clientRequestId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ValidationDomainException("Task title cannot be empty.");

        Id = id;
        UserId = userId;
        ProjectId = projectId;
        ClientRequestId = clientRequestId;
        Title = title.Trim();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Priority = priority;
        RecurrenceRule = recurrenceRule;
        Status = TaskItemStatus.Active;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;

        ApplySchedule(dueDate, dueTime, timeZoneId);
    }

    public void UpdateDetails(
        string title,
        string? note,
        Priority priority,
        Guid projectId,
        DateOnly? dueDate,
        TimeOnly? dueTime,
        string timeZoneId,
        RecurrenceRule? recurrenceRule,
        DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ValidationDomainException("Task title cannot be empty.");

        Title = title.Trim();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Priority = priority;
        ProjectId = projectId;
        RecurrenceRule = recurrenceRule;
        UpdatedAtUtc = nowUtc;

        ApplySchedule(dueDate, dueTime, timeZoneId);
    }

    public void ReplaceLabels(IEnumerable<Guid> labelIds)
    {
        _taskLabels.Clear();
        foreach (var labelId in labelIds.Distinct())
        {
            _taskLabels.Add(new TaskLabel(Id, labelId));
        }
    }

    public void Complete(DateOnly localToday, IRecurrenceCalculator recurrenceCalculator, DateTimeOffset nowUtc)
    {
        if (DeletedAtUtc is not null)
            throw new ValidationDomainException("Cannot complete a deleted task.");

        if (RecurrenceRule is null)
        {
            Status = TaskItemStatus.Completed;
            CompletedAtUtc = nowUtc;
            UpdatedAtUtc = nowUtc;
            return;
        }

        var currentDate = DueDate ?? localToday;
        var currentSchedule = new LocalSchedule(currentDate, DueTime, TimeZoneId);
        var tz = TimeZoneHelper.ResolveTimeZone(TimeZoneId);
        var nextSchedule = recurrenceCalculator.ComputeNextOccurrence(RecurrenceRule, currentSchedule, localToday, tz);

        ApplySchedule(nextSchedule.DueDate, nextSchedule.DueTime, nextSchedule.TimeZoneId);
        Status = TaskItemStatus.Active;
        CompletedAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    public void SoftDelete(DateTimeOffset nowUtc)
    {
        DeletedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void Reopen(DateTimeOffset nowUtc)
    {
        if (DeletedAtUtc is not null)
            throw new ValidationDomainException("Cannot reopen a deleted task.");

        Status = TaskItemStatus.Active;
        CompletedAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    public void Reschedule(DateOnly? dueDate, TimeOnly? dueTime, string timeZoneId, DateTimeOffset nowUtc)
    {
        if (DeletedAtUtc is not null)
            throw new ValidationDomainException("Cannot reschedule a deleted task.");

        ApplySchedule(dueDate, dueTime, timeZoneId);
        UpdatedAtUtc = nowUtc;
    }

    public void Restore(
        TaskItemStatus status,
        DateOnly? dueDate,
        TimeOnly? dueTime,
        string timeZoneId,
        DateTimeOffset? dueAtUtc,
        RecurrenceRule? recurrenceRule,
        DateTimeOffset? completedAtUtc,
        DateTimeOffset? deletedAtUtc,
        DateTimeOffset nowUtc)
    {
        Status = status;
        DueDate = dueDate;
        DueTime = dueTime;
        HasTime = dueTime.HasValue && dueDate.HasValue;
        TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId;
        DueAtUtc = dueAtUtc;
        RecurrenceRule = recurrenceRule;
        CompletedAtUtc = completedAtUtc;
        DeletedAtUtc = deletedAtUtc;
        UpdatedAtUtc = nowUtc;
    }

    private void ApplySchedule(DateOnly? dueDate, TimeOnly? dueTime, string timeZoneId)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        TimeZoneId = tz.Id;
        DueDate = dueDate;
        DueTime = dueDate.HasValue ? dueTime : null;
        HasTime = DueDate.HasValue && DueTime.HasValue;
        DueAtUtc = HasTime
            ? TimeZoneHelper.ToUtcInstant(DueDate!.Value, DueTime!.Value, tz)
            : null;
    }
}

public sealed class TaskLabel
{
    public Guid TaskId { get; private set; }
    public Guid LabelId { get; private set; }

    private TaskLabel() { }

    public TaskLabel(Guid taskId, Guid labelId)
    {
        TaskId = taskId;
        LabelId = labelId;
    }
}

public sealed class UndoAction
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid TaskId { get; private set; }
    public string ActionType { get; private set; } = string.Empty;
    public string SnapshotPayload { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevertedAtUtc { get; private set; }

    private UndoAction() { }

    public UndoAction(
        Guid id,
        Guid userId,
        Guid taskId,
        string actionType,
        string snapshotPayload,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
    {
        Id = id;
        UserId = userId;
        TaskId = taskId;
        ActionType = actionType;
        SnapshotPayload = snapshotPayload;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool CanRevert(DateTimeOffset nowUtc) => RevertedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void MarkReverted(DateTimeOffset nowUtc) => RevertedAtUtc = nowUtc;
}
