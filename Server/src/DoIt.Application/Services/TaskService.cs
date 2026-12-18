using System.Text.Json;
using DoIt.Application.Abstractions;
using DoIt.Application.DTOs;
using DoIt.Domain;
using DoIt.Domain.Entities;
using DoIt.Domain.Exceptions;
using DoIt.Domain.Parsing;
using DoIt.Domain.Recurrence;
using DoIt.Domain.Time;
using DoIt.Domain.ValueObjects;

namespace DoIt.Application.Services;

internal sealed record TaskSnapshot(
    TaskItemStatus Status,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    string TimeZoneId,
    DateTimeOffset? DueAtUtc,
    RecurrenceRule? RecurrenceRule,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? DeletedAtUtc);

internal sealed record BulkTaskSnapshotItem(Guid TaskId, TaskSnapshot Snapshot);

public sealed class TaskService(
    ITaskRepository tasks,
    IProjectRepository projects,
    ILabelRepository labels,
    IUndoActionRepository undoActions,
    IUnitOfWork unitOfWork,
    ITaskInputParser parser,
    IRecurrenceCalculator recurrenceCalculator,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan UndoTtl = TimeSpan.FromMinutes(10);

    public async Task<TaskDto> QuickAddAsync(Guid userId, string timeZoneId, QuickAddRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RawInput))
            throw new ValidationDomainException("Task input cannot be empty.");

        if (request.ClientRequestId.HasValue)
        {
            var existing = await tasks.GetByClientRequestIdAsync(userId, request.ClientRequestId.Value, ct);
            if (existing is not null)
            {
                return await HydrateSingleAsync(userId, existing, ct);
            }
        }

        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var draft = parser.Parse(request.RawInput, tz.Id);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var project = await ResolveOrCreateProjectAsync(userId, draft.ProjectName, token);
            var resolvedLabels = await ResolveOrCreateLabelsAsync(userId, draft.Labels, token);

            var task = new TaskItem(
                Guid.NewGuid(),
                userId,
                project.Id,
                draft.Title,
                request.Note,
                draft.Priority,
                draft.DueDate,
                draft.DueTime,
                tz.Id,
                draft.RecurrenceRule,
                now,
                request.ClientRequestId);

            task.ReplaceLabels(resolvedLabels.Select(l => l.Id));
            await tasks.AddAsync(task, token);
            return MapTask(task, project, resolvedLabels);
        }, ct);
    }

    public async Task<TaskDto> CreateAsync(Guid userId, string timeZoneId, CreateTaskRequest request, CancellationToken ct = default)
    {
        if (request.ClientRequestId.HasValue)
        {
            var existing = await tasks.GetByClientRequestIdAsync(userId, request.ClientRequestId.Value, ct);
            if (existing is not null)
                return await HydrateSingleAsync(userId, existing, ct);
        }

        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var project = request.ProjectId.HasValue
                ? await projects.GetByIdAsync(userId, request.ProjectId.Value, token) ?? throw new NotFoundException("Project not found.")
                : await projects.GetInboxAsync(userId, token) ?? throw new NotFoundException("Inbox project not found.");

            var resolvedLabels = request.LabelIds is { Count: > 0 }
                ? await labels.GetByIdsAsync(userId, request.LabelIds, token)
                : [];

            var task = new TaskItem(
                Guid.NewGuid(),
                userId,
                project.Id,
                request.Title,
                request.Note,
                request.Priority,
                request.DueDate,
                request.DueTime,
                tz.Id,
                request.RecurrenceRule,
                now,
                request.ClientRequestId);

            task.ReplaceLabels(resolvedLabels.Select(l => l.Id));
            await tasks.AddAsync(task, token);
            return MapTask(task, project, resolvedLabels);
        }, ct);
    }

    public async Task<TaskDto> UpdateAsync(Guid userId, Guid taskId, string timeZoneId, UpdateTaskRequest request, CancellationToken ct = default)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await tasks.GetByIdAsync(userId, taskId, token)
                ?? throw new NotFoundException("Task not found.");

            var project = await projects.GetByIdAsync(userId, request.ProjectId, token)
                ?? throw new NotFoundException("Project not found.");

            var resolvedLabels = request.LabelIds.Count > 0
                ? await labels.GetByIdsAsync(userId, request.LabelIds, token)
                : [];

            task.UpdateDetails(
                request.Title,
                request.Note,
                request.Priority,
                project.Id,
                request.DueDate,
                request.DueTime,
                tz.Id,
                request.RecurrenceRule,
                now);
            task.ReplaceLabels(resolvedLabels.Select(l => l.Id));

            return MapTask(task, project, resolvedLabels);
        }, ct);
    }

    public async Task<TaskMutationResponse> CompleteAsync(Guid userId, Guid taskId, string timeZoneId, CancellationToken ct = default)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var localToday = TimeZoneHelper.GetLocalToday(timeProvider, tz);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await tasks.GetByIdAsync(userId, taskId, token)
                ?? throw new NotFoundException("Task not found.");

            var snapshot = CreateSnapshot(task);
            var actionType = task.RecurrenceRule is null ? "CompleteTask" : "CompleteRecurringTask";
            var undo = new UndoAction(
                Guid.NewGuid(),
                userId,
                task.Id,
                actionType,
                JsonSerializer.Serialize(snapshot),
                now,
                now.Add(UndoTtl));

            task.Complete(localToday, recurrenceCalculator, now);
            await undoActions.AddAsync(undo, token);

            var dto = await HydrateSingleAsync(userId, task, token);
            return new TaskMutationResponse(dto, undo.Id, undo.ExpiresAtUtc);
        }, ct);
    }

    public async Task<DeleteTaskResponse> DeleteAsync(Guid userId, Guid taskId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await tasks.GetByIdAsync(userId, taskId, token)
                ?? throw new NotFoundException("Task not found.");

            var snapshot = CreateSnapshot(task);
            var undo = new UndoAction(
                Guid.NewGuid(),
                userId,
                task.Id,
                "DeleteTask",
                JsonSerializer.Serialize(snapshot),
                now,
                now.Add(UndoTtl));

            task.SoftDelete(now);
            await undoActions.AddAsync(undo, token);

            return new DeleteTaskResponse(task.Id, undo.Id, undo.ExpiresAtUtc);
        }, ct);
    }

    public async Task<TaskDto> ReopenAsync(Guid userId, Guid taskId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await tasks.GetByIdAsync(userId, taskId, token)
                ?? throw new NotFoundException("Task not found.");
            task.Reopen(now);
            return await HydrateSingleAsync(userId, task, token);
        }, ct);
    }

    public async Task<TaskMutationResponse> RescheduleAsync(
        Guid userId,
        Guid taskId,
        string timeZoneId,
        RescheduleTaskRequest request,
        CancellationToken ct = default)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var task = await tasks.GetByIdAsync(userId, taskId, token)
                ?? throw new NotFoundException("Task not found.");

            var snapshot = CreateSnapshot(task);
            var undo = new UndoAction(
                Guid.NewGuid(),
                userId,
                task.Id,
                "RescheduleTask",
                JsonSerializer.Serialize(snapshot),
                now,
                now.Add(UndoTtl));

            var effectiveTime = request.DueTime ?? (request.DueDate.HasValue ? task.DueTime : null);
            task.Reschedule(request.DueDate, effectiveTime, tz.Id, now);
            await undoActions.AddAsync(undo, token);

            var dto = await HydrateSingleAsync(userId, task, token);
            return new TaskMutationResponse(dto, undo.Id, undo.ExpiresAtUtc);
        }, ct);
    }

    public async Task<BulkRescheduleResponse> BulkRescheduleAsync(
        Guid userId,
        string timeZoneId,
        BulkRescheduleRequest request,
        CancellationToken ct = default)
    {
        if (request.TaskIds.Count == 0)
            throw new ValidationDomainException("At least one task ID is required.");

        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var items = await tasks.GetByIdsAsync(userId, request.TaskIds, token);
            if (items.Count == 0)
                throw new NotFoundException("No matching tasks found.");

            var snapshots = items.Select(t => new BulkTaskSnapshotItem(t.Id, CreateSnapshot(t))).ToList();
            var undo = new UndoAction(
                Guid.NewGuid(),
                userId,
                Guid.Empty,
                "BulkReschedule",
                JsonSerializer.Serialize(snapshots),
                now,
                now.Add(UndoTtl));

            foreach (var task in items)
            {
                task.Reschedule(request.NewDueDate, task.DueTime, tz.Id, now);
            }

            await undoActions.AddAsync(undo, token);
            var dtos = await HydrateManyAsync(userId, items, token);
            return new BulkRescheduleResponse(dtos, undo.Id, undo.ExpiresAtUtc);
        }, ct);
    }

    public async Task<TaskDto> UndoAsync(Guid userId, Guid actionId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var action = await undoActions.GetByIdAsync(userId, actionId, token)
                ?? throw new NotFoundException("Undo action not found.");

            if (!action.CanRevert(now))
                throw new ValidationDomainException("This undo action has expired or was already reverted.");

            if (action.ActionType == "BulkReschedule")
            {
                var bulkSnapshots = JsonSerializer.Deserialize<List<BulkTaskSnapshotItem>>(action.SnapshotPayload)
                    ?? throw new ValidationDomainException("Corrupt undo payload.");
                var bulkTasks = await tasks.GetByIdsAsync(userId, bulkSnapshots.Select(s => s.TaskId), token);
                var byId = bulkTasks.ToDictionary(t => t.Id);

                foreach (var item in bulkSnapshots)
                {
                    if (byId.TryGetValue(item.TaskId, out var t))
                    {
                        RestoreFromSnapshot(t, item.Snapshot, now);
                    }
                }

                action.MarkReverted(now);
                var restored = await HydrateManyAsync(userId, bulkTasks, token);
                return restored.FirstOrDefault() ?? throw new NotFoundException("No target tasks remain.");
            }

            var task = await tasks.GetByIdIncludingDeletedAsync(userId, action.TaskId, token)
                ?? throw new NotFoundException("Target task no longer exists.");

            var snapshot = JsonSerializer.Deserialize<TaskSnapshot>(action.SnapshotPayload)
                ?? throw new ValidationDomainException("Corrupt undo payload.");

            RestoreFromSnapshot(task, snapshot, now);

            action.MarkReverted(now);
            return await HydrateSingleAsync(userId, task, token);
        }, ct);
    }

    public async Task<TodayViewResponse> GetTodayAsync(Guid userId, string timeZoneId, CancellationToken ct = default)
    {
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var localToday = TimeZoneHelper.GetLocalToday(timeProvider, tz);
        var localDayStartUtc = TimeZoneHelper.ToUtcInstant(localToday, TimeOnly.MinValue, tz);

        var active = await tasks.GetActiveByUserAsync(userId, ct);
        var hydrated = await HydrateManyAsync(userId, active, ct);
        var completedTodayCount = await tasks.CountCompletedSinceAsync(userId, localDayStartUtc, ct);

        var overdue = SortTasks(hydrated.Where(t => t.DueDate.HasValue && t.DueDate.Value < localToday));
        var today = SortTasks(hydrated.Where(t => t.DueDate.HasValue && t.DueDate.Value == localToday));

        return new TodayViewResponse(localToday, overdue, today, completedTodayCount);
    }

    public async Task<IReadOnlyList<TaskDto>> GetCompletedAsync(Guid userId, int limit = 50, CancellationToken ct = default)
    {
        var clamped = Math.Clamp(limit, 1, 200);
        var completed = await tasks.GetCompletedAsync(userId, clamped, ct);
        return await HydrateManyAsync(userId, completed, ct);
    }

    public async Task<UpcomingViewResponse> GetUpcomingAsync(Guid userId, string timeZoneId, int days = 14, CancellationToken ct = default)
    {
        var clampedDays = Math.Clamp(days, 1, 90);
        var tz = TimeZoneHelper.ResolveTimeZone(timeZoneId);
        var localToday = TimeZoneHelper.GetLocalToday(timeProvider, tz);
        var endExclusive = localToday.AddDays(clampedDays);

        var active = await tasks.GetActiveByUserAsync(userId, ct);
        var hydrated = await HydrateManyAsync(userId, active, ct);

        var groups = hydrated
            .Where(t => t.DueDate.HasValue && t.DueDate.Value >= localToday && t.DueDate.Value < endExclusive)
            .GroupBy(t => t.DueDate!.Value)
            .OrderBy(g => g.Key)
            .Select(g => new UpcomingDayGroup(g.Key, SortTasks(g)))
            .ToList();

        return new UpcomingViewResponse(localToday, groups);
    }

    public async Task<IReadOnlyList<TaskDto>> GetInboxAsync(Guid userId, CancellationToken ct = default)
    {
        var inbox = await projects.GetInboxAsync(userId, ct)
            ?? throw new NotFoundException("Inbox project not found.");
        var items = await tasks.GetByProjectAsync(userId, inbox.Id, ct);
        return SortTasks(await HydrateManyAsync(userId, items, ct));
    }

    public async Task<IReadOnlyList<TaskDto>> GetByProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default)
    {
        _ = await projects.GetByIdAsync(userId, projectId, ct)
            ?? throw new NotFoundException("Project not found.");
        var items = await tasks.GetByProjectAsync(userId, projectId, ct);
        return SortTasks(await HydrateManyAsync(userId, items, ct));
    }

    public async Task<IReadOnlyList<TaskDto>> GetByLabelAsync(Guid userId, Guid labelId, CancellationToken ct = default)
    {
        _ = await labels.GetByIdAsync(userId, labelId, ct)
            ?? throw new NotFoundException("Label not found.");
        var items = await tasks.GetByLabelAsync(userId, labelId, ct);
        return SortTasks(await HydrateManyAsync(userId, items, ct));
    }

    public async Task<IReadOnlyList<TaskDto>> SearchAsync(Guid userId, string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var items = await tasks.SearchAsync(userId, query.Trim(), ct);
        return SortTasks(await HydrateManyAsync(userId, items, ct));
    }

    private async Task<Project> ResolveOrCreateProjectAsync(Guid userId, string? projectName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(projectName))
        {
            return await projects.GetInboxAsync(userId, ct)
                ?? throw new NotFoundException("Inbox project not found.");
        }

        var normalized = projectName.Trim().ToLowerInvariant();
        var existing = await projects.GetByNormalizedNameAsync(userId, normalized, ct);
        if (existing is not null) return existing;

        var created = new Project(Guid.NewGuid(), userId, projectName.Trim(), "#4F6D7A", isInbox: false, sortOrder: 100);
        await projects.AddAsync(created, ct);
        return created;
    }

    private async Task<IReadOnlyList<Label>> ResolveOrCreateLabelsAsync(Guid userId, IReadOnlyList<string> names, CancellationToken ct)
    {
        if (names.Count == 0) return [];

        var normalized = names.Select(n => n.Trim().ToLowerInvariant()).Distinct().ToArray();
        var existing = await labels.GetByNormalizedNamesAsync(userId, normalized, ct);
        var byNorm = existing.ToDictionary(l => l.NormalizedName, StringComparer.OrdinalIgnoreCase);

        var result = new List<Label>();
        foreach (var rawName in names)
        {
            var norm = rawName.Trim().ToLowerInvariant();
            if (!byNorm.TryGetValue(norm, out var label))
            {
                label = new Label(Guid.NewGuid(), userId, rawName.Trim());
                await labels.AddAsync(label, ct);
                byNorm[norm] = label;
            }
            result.Add(label);
        }

        return result;
    }

    private async Task<TaskDto> HydrateSingleAsync(Guid userId, TaskItem task, CancellationToken ct)
    {
        var list = await HydrateManyAsync(userId, [task], ct);
        return list[0];
    }

    private async Task<IReadOnlyList<TaskDto>> HydrateManyAsync(Guid userId, IReadOnlyList<TaskItem> items, CancellationToken ct)
    {
        if (items.Count == 0) return [];

        var allProjects = (await projects.GetAllByUserAsync(userId, ct)).ToDictionary(p => p.Id);
        var allLabels = (await labels.GetAllByUserAsync(userId, ct)).ToDictionary(l => l.Id);

        return items.Select(t =>
        {
            var project = allProjects.TryGetValue(t.ProjectId, out var p)
                ? p
                : new Project(t.ProjectId, userId, "Inbox", isInbox: true);
            var taskLabels = t.TaskLabels
                .Select(tl => allLabels.TryGetValue(tl.LabelId, out var l) ? l : null)
                .Where(l => l is not null)
                .Cast<Label>()
                .ToList();
            return MapTask(t, project, taskLabels);
        }).ToList();
    }

    private static IReadOnlyList<TaskDto> SortTasks(IEnumerable<TaskDto> items) =>
        items
            .OrderBy(t => t.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(t => t.HasTime)
            .ThenBy(t => t.DueTime ?? TimeOnly.MaxValue)
            .ThenBy(t => (int)t.Priority)
            .ThenBy(t => t.CreatedAtUtc)
            .ToList();

    private static TaskSnapshot CreateSnapshot(TaskItem task) =>
        new(
            task.Status,
            task.DueDate,
            task.DueTime,
            task.TimeZoneId,
            task.DueAtUtc,
            task.RecurrenceRule,
            task.CompletedAtUtc,
            task.DeletedAtUtc);

    private static void RestoreFromSnapshot(TaskItem task, TaskSnapshot snapshot, DateTimeOffset nowUtc) =>
        task.Restore(
            snapshot.Status,
            snapshot.DueDate,
            snapshot.DueTime,
            snapshot.TimeZoneId,
            snapshot.DueAtUtc,
            snapshot.RecurrenceRule,
            snapshot.CompletedAtUtc,
            snapshot.DeletedAtUtc,
            nowUtc);

    private static TaskDto MapTask(TaskItem task, Project project, IReadOnlyList<Label> taskLabels) =>
        new(
            task.Id,
            task.ProjectId,
            new ProjectSummaryDto(project.Id, project.Name, project.ColorHex, project.IsInbox),
            task.Title,
            task.Note,
            task.Priority,
            task.DueDate,
            task.DueTime,
            task.HasTime,
            task.TimeZoneId,
            task.DueAtUtc,
            task.RecurrenceRule,
            task.Status,
            task.CompletedAtUtc,
            task.CreatedAtUtc,
            task.UpdatedAtUtc,
            taskLabels.Select(l => new LabelSummaryDto(l.Id, l.Name, l.ColorHex)).ToList());
}
