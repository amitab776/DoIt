using DoIt.Domain;
using DoIt.Domain.ValueObjects;

namespace DoIt.Application.DTOs;

public sealed record UserDto(Guid Id, string Email, string DisplayName, string DefaultTimeZone);

public sealed record RegisterRequest(string Email, string Password, string DisplayName, string? DefaultTimeZone);

public sealed record LoginRequest(string Email, string Password);

public sealed record UpdatePreferencesRequest(string? DisplayName, string? DefaultTimeZone);

public sealed record AuthResult(string AccessToken, int ExpiresInSeconds, string RefreshToken, UserDto User);

public sealed record AuthResponse(string AccessToken, int ExpiresInSeconds, UserDto User);

public sealed record LabelSummaryDto(Guid Id, string Name, string ColorHex);

public sealed record ProjectSummaryDto(Guid Id, string Name, string ColorHex, bool IsInbox);

public sealed record TaskDto(
    Guid Id,
    Guid ProjectId,
    ProjectSummaryDto Project,
    string Title,
    string? Note,
    Priority Priority,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    bool HasTime,
    string TimeZoneId,
    DateTimeOffset? DueAtUtc,
    RecurrenceRule? RecurrenceRule,
    TaskItemStatus Status,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyList<LabelSummaryDto> Labels);

public sealed record QuickAddRequest(string RawInput, string? Note = null, Guid? ClientRequestId = null);

public sealed record CreateTaskRequest(
    string Title,
    string? Note,
    Priority Priority,
    Guid? ProjectId,
    IReadOnlyList<Guid>? LabelIds,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    RecurrenceRule? RecurrenceRule,
    Guid? ClientRequestId = null);

public sealed record UpdateTaskRequest(
    string Title,
    string? Note,
    Priority Priority,
    Guid ProjectId,
    IReadOnlyList<Guid> LabelIds,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    RecurrenceRule? RecurrenceRule);

public sealed record RescheduleTaskRequest(DateOnly? DueDate, TimeOnly? DueTime = null);

public sealed record BulkRescheduleRequest(IReadOnlyList<Guid> TaskIds, DateOnly NewDueDate);

public sealed record BulkRescheduleResponse(
    IReadOnlyList<TaskDto> Tasks,
    Guid UndoActionId,
    DateTimeOffset UndoExpiresAtUtc);

public sealed record TaskMutationResponse(
    TaskDto Task,
    Guid? UndoActionId,
    DateTimeOffset? UndoExpiresAtUtc);

public sealed record DeleteTaskResponse(
    Guid DeletedTaskId,
    Guid UndoActionId,
    DateTimeOffset UndoExpiresAtUtc);

public sealed record TodayViewResponse(
    DateOnly LocalToday,
    IReadOnlyList<TaskDto> Overdue,
    IReadOnlyList<TaskDto> Today,
    int CompletedTodayCount = 0);

public sealed record UpcomingDayGroup(DateOnly Date, IReadOnlyList<TaskDto> Tasks);

public sealed record UpcomingViewResponse(DateOnly StartDate, IReadOnlyList<UpcomingDayGroup> Days);

public sealed record ProjectDto(Guid Id, string Name, string ColorHex, bool IsInbox, int SortOrder, int ActiveTaskCount);

public sealed record CreateProjectRequest(string Name, string? ColorHex = null);

public sealed record UpdateProjectRequest(string Name, string? ColorHex = null);

public sealed record LabelDto(Guid Id, string Name, string ColorHex, int ActiveTaskCount);

public sealed record CreateLabelRequest(string Name, string? ColorHex = null);

public sealed record UpdateLabelRequest(string Name, string? ColorHex = null);

public sealed record ExportProjectDto(Guid Id, string Name, string ColorHex, bool IsInbox, int SortOrder);

public sealed record ExportLabelDto(Guid Id, string Name, string ColorHex);

public sealed record ExportTaskDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? Note,
    Priority Priority,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    string TimeZoneId,
    RecurrenceRule? RecurrenceRule,
    TaskItemStatus Status,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<Guid> LabelIds);

public sealed record DoItExportDto(
    int Version,
    DateTimeOffset ExportedAtUtc,
    string DefaultTimeZone,
    IReadOnlyList<ExportProjectDto> Projects,
    IReadOnlyList<ExportLabelDto> Labels,
    IReadOnlyList<ExportTaskDto> Tasks);

public sealed record ImportResultDto(int ProjectsImported, int LabelsImported, int TasksImported);
