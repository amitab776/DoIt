using DoIt.Application.Abstractions;
using DoIt.Application.DTOs;
using DoIt.Domain.Entities;
using DoIt.Domain.Exceptions;

namespace DoIt.Application.Services;

public sealed class OrganizationService(
    IProjectRepository projects,
    ILabelRepository labels,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await projects.GetAllByUserAsync(userId, ct);
        var counts = await projects.GetActiveTaskCountsAsync(userId, ct);
        return list
            .OrderByDescending(p => p.IsInbox)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .Select(p => new ProjectDto(p.Id, p.Name, p.ColorHex, p.IsInbox, p.SortOrder, counts.GetValueOrDefault(p.Id)))
            .ToList();
    }

    public async Task<ProjectDto> CreateProjectAsync(Guid userId, CreateProjectRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationDomainException("Project name is required.");

        var norm = request.Name.Trim().ToLowerInvariant();
        if (await projects.GetByNormalizedNameAsync(userId, norm, ct) is not null)
            throw new ConflictException($"Project '{request.Name.Trim()}' already exists.");

        var project = new Project(Guid.NewGuid(), userId, request.Name, request.ColorHex ?? "#4F6D7A");
        await projects.AddAsync(project, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return new ProjectDto(project.Id, project.Name, project.ColorHex, project.IsInbox, project.SortOrder, 0);
    }

    public async Task<ProjectDto> UpdateProjectAsync(Guid userId, Guid projectId, UpdateProjectRequest request, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(userId, projectId, ct)
            ?? throw new NotFoundException("Project not found.");
        if (project.IsInbox)
            throw new ValidationDomainException("The Inbox project cannot be renamed.");

        project.Rename(request.Name, request.ColorHex);
        await unitOfWork.SaveChangesAsync(ct);

        var counts = await projects.GetActiveTaskCountsAsync(userId, ct);
        return new ProjectDto(project.Id, project.Name, project.ColorHex, project.IsInbox, project.SortOrder, counts.GetValueOrDefault(project.Id));
    }

    public async Task DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(userId, projectId, ct)
            ?? throw new NotFoundException("Project not found.");
        if (project.IsInbox)
            throw new ValidationDomainException("The Inbox project cannot be deleted.");

        project.SoftDelete(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<LabelDto>> GetLabelsAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await labels.GetAllByUserAsync(userId, ct);
        var counts = await labels.GetActiveTaskCountsAsync(userId, ct);
        return list
            .OrderBy(l => l.Name)
            .Select(l => new LabelDto(l.Id, l.Name, l.ColorHex, counts.GetValueOrDefault(l.Id)))
            .ToList();
    }

    public async Task<LabelDto> CreateLabelAsync(Guid userId, CreateLabelRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationDomainException("Label name is required.");

        var norm = request.Name.Trim().ToLowerInvariant();
        var existing = await labels.GetByNormalizedNamesAsync(userId, [norm], ct);
        if (existing.Count > 0)
            throw new ConflictException($"Label '{request.Name.Trim()}' already exists.");

        var label = new Label(Guid.NewGuid(), userId, request.Name, request.ColorHex ?? "#6B7280");
        await labels.AddAsync(label, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return new LabelDto(label.Id, label.Name, label.ColorHex, 0);
    }

    public async Task<LabelDto> UpdateLabelAsync(Guid userId, Guid labelId, UpdateLabelRequest request, CancellationToken ct = default)
    {
        var label = await labels.GetByIdAsync(userId, labelId, ct)
            ?? throw new NotFoundException("Label not found.");

        label.Rename(request.Name, request.ColorHex);
        await unitOfWork.SaveChangesAsync(ct);

        var counts = await labels.GetActiveTaskCountsAsync(userId, ct);
        return new LabelDto(label.Id, label.Name, label.ColorHex, counts.GetValueOrDefault(label.Id));
    }

    public async Task DeleteLabelAsync(Guid userId, Guid labelId, CancellationToken ct = default)
    {
        var label = await labels.GetByIdAsync(userId, labelId, ct)
            ?? throw new NotFoundException("Label not found.");

        label.SoftDelete(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
    }
}

public sealed class ExportImportService(
    IUserRepository users,
    IProjectRepository projects,
    ILabelRepository labels,
    ITaskRepository tasks,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<DoItExportDto> ExportAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User not found.");
        var userProjects = await projects.GetAllByUserAsync(userId, ct);
        var userLabels = await labels.GetAllByUserAsync(userId, ct);
        var userTasks = await tasks.GetAllForExportAsync(userId, ct);

        return new DoItExportDto(
            Version: 1,
            ExportedAtUtc: timeProvider.GetUtcNow(),
            DefaultTimeZone: user.DefaultTimeZone,
            Projects: userProjects.Select(p => new ExportProjectDto(p.Id, p.Name, p.ColorHex, p.IsInbox, p.SortOrder)).ToList(),
            Labels: userLabels.Select(l => new ExportLabelDto(l.Id, l.Name, l.ColorHex)).ToList(),
            Tasks: userTasks.Select(t => new ExportTaskDto(
                t.Id,
                t.ProjectId,
                t.Title,
                t.Note,
                t.Priority,
                t.DueDate,
                t.DueTime,
                t.TimeZoneId,
                t.RecurrenceRule,
                t.Status,
                t.CompletedAtUtc,
                t.CreatedAtUtc,
                t.TaskLabels.Select(tl => tl.LabelId).ToList())).ToList());
    }

    public async Task<ImportResultDto> ImportAsync(Guid userId, DoItExportDto payload, CancellationToken ct = default)
    {
        if (payload.Version != 1)
            throw new ValidationDomainException($"Unsupported export version '{payload.Version}'.");

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var existingProjects = (await projects.GetAllByUserAsync(userId, token)).ToDictionary(p => p.NormalizedName);
            var projectMap = new Dictionary<Guid, Guid>();
            var projectsImported = 0;

            foreach (var p in payload.Projects)
            {
                var norm = p.Name.Trim().ToLowerInvariant();
                if (existingProjects.TryGetValue(norm, out var existing))
                {
                    projectMap[p.Id] = existing.Id;
                }
                else
                {
                    var created = new Project(Guid.NewGuid(), userId, p.Name, p.ColorHex, p.IsInbox, p.SortOrder);
                    await projects.AddAsync(created, token);
                    existingProjects[norm] = created;
                    projectMap[p.Id] = created.Id;
                    projectsImported++;
                }
            }

            var inbox = await projects.GetInboxAsync(userId, token)
                ?? throw new NotFoundException("Inbox project not found.");

            var existingLabels = (await labels.GetAllByUserAsync(userId, token)).ToDictionary(l => l.NormalizedName);
            var labelMap = new Dictionary<Guid, Guid>();
            var labelsImported = 0;

            foreach (var l in payload.Labels)
            {
                var norm = l.Name.Trim().ToLowerInvariant();
                if (existingLabels.TryGetValue(norm, out var existing))
                {
                    labelMap[l.Id] = existing.Id;
                }
                else
                {
                    var created = new Label(Guid.NewGuid(), userId, l.Name, l.ColorHex);
                    await labels.AddAsync(created, token);
                    existingLabels[norm] = created;
                    labelMap[l.Id] = created.Id;
                    labelsImported++;
                }
            }

            var existingTasks = (await tasks.GetAllForExportAsync(userId, token))
                .Select(t => (t.Title, t.DueDate, t.CreatedAtUtc))
                .ToHashSet();

            var tasksImported = 0;
            foreach (var t in payload.Tasks)
            {
                if (existingTasks.Contains((t.Title, t.DueDate, t.CreatedAtUtc)))
                    continue;

                var targetProjectId = projectMap.GetValueOrDefault(t.ProjectId, inbox.Id);
                var task = new TaskItem(
                    Guid.NewGuid(),
                    userId,
                    targetProjectId,
                    t.Title,
                    t.Note,
                    t.Priority,
                    t.DueDate,
                    t.DueTime,
                    t.TimeZoneId,
                    t.RecurrenceRule,
                    t.CreatedAtUtc);

                if (t.Status == Domain.TaskItemStatus.Completed)
                {
                    task.Restore(
                        t.Status,
                        task.DueDate,
                        task.DueTime,
                        task.TimeZoneId,
                        task.DueAtUtc,
                        task.RecurrenceRule,
                        t.CompletedAtUtc ?? now,
                        null,
                        now);
                }

                var mappedLabels = t.LabelIds
                    .Where(labelMap.ContainsKey)
                    .Select(id => labelMap[id])
                    .ToList();
                task.ReplaceLabels(mappedLabels);

                await tasks.AddAsync(task, token);
                tasksImported++;
            }

            return new ImportResultDto(projectsImported, labelsImported, tasksImported);
        }, ct);
    }
}
