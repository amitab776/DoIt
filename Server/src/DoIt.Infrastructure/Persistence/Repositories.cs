using DoIt.Application.Abstractions;
using DoIt.Domain;
using DoIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DoIt.Infrastructure.Persistence;

public sealed class EfUnitOfWork(DoItDbContext db) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await action(ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var result = await action(ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        });
    }
}

public sealed class UserRepository(DoItDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<bool> AnyUsersAsync(CancellationToken ct = default) =>
        db.Users.AnyAsync(ct);

    public async Task AddAsync(User user, CancellationToken ct = default) =>
        await db.Users.AddAsync(user, ct);
}

public sealed class ProjectRepository(DoItDbContext db) : IProjectRepository
{
    public async Task<IReadOnlyList<Project>> GetAllByUserAsync(Guid userId, CancellationToken ct = default) =>
        await db.Projects.Where(p => p.UserId == userId).ToListAsync(ct);

    public Task<Project?> GetByIdAsync(Guid userId, Guid projectId, CancellationToken ct = default) =>
        db.Projects.FirstOrDefaultAsync(p => p.UserId == userId && p.Id == projectId, ct);

    public Task<Project?> GetInboxAsync(Guid userId, CancellationToken ct = default) =>
        db.Projects.FirstOrDefaultAsync(p => p.UserId == userId && p.IsInbox, ct);

    public Task<Project?> GetByNormalizedNameAsync(Guid userId, string normalizedName, CancellationToken ct = default) =>
        db.Projects.FirstOrDefaultAsync(p => p.UserId == userId && p.NormalizedName == normalizedName, ct);

    public async Task<IReadOnlyDictionary<Guid, int>> GetActiveTaskCountsAsync(Guid userId, CancellationToken ct = default) =>
        await db.Tasks
            .Where(t => t.UserId == userId && t.Status == TaskItemStatus.Active)
            .GroupBy(t => t.ProjectId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task AddAsync(Project project, CancellationToken ct = default) =>
        await db.Projects.AddAsync(project, ct);
}

public sealed class LabelRepository(DoItDbContext db) : ILabelRepository
{
    public async Task<IReadOnlyList<Label>> GetAllByUserAsync(Guid userId, CancellationToken ct = default) =>
        await db.Labels.Where(l => l.UserId == userId).ToListAsync(ct);

    public Task<Label?> GetByIdAsync(Guid userId, Guid labelId, CancellationToken ct = default) =>
        db.Labels.FirstOrDefaultAsync(l => l.UserId == userId && l.Id == labelId, ct);

    public async Task<IReadOnlyList<Label>> GetByIdsAsync(Guid userId, IEnumerable<Guid> labelIds, CancellationToken ct = default)
    {
        var ids = labelIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await db.Labels.Where(l => l.UserId == userId && ids.Contains(l.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Label>> GetByNormalizedNamesAsync(Guid userId, IEnumerable<string> normalizedNames, CancellationToken ct = default)
    {
        var norms = normalizedNames.Distinct().ToArray();
        if (norms.Length == 0) return [];
        return await db.Labels.Where(l => l.UserId == userId && norms.Contains(l.NormalizedName)).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetActiveTaskCountsAsync(Guid userId, CancellationToken ct = default) =>
        await db.TaskLabels
            .Join(
                db.Tasks.Where(t => t.UserId == userId && t.Status == TaskItemStatus.Active),
                tl => tl.TaskId,
                t => t.Id,
                (tl, _) => tl.LabelId)
            .GroupBy(id => id)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task AddAsync(Label label, CancellationToken ct = default) =>
        await db.Labels.AddAsync(label, ct);
}

public sealed class TaskRepository(DoItDbContext db) : ITaskRepository
{
    public Task<TaskItem?> GetByIdAsync(Guid userId, Guid taskId, CancellationToken ct = default) =>
        db.Tasks.Include(t => t.TaskLabels).FirstOrDefaultAsync(t => t.UserId == userId && t.Id == taskId, ct);

    public Task<TaskItem?> GetByIdIncludingDeletedAsync(Guid userId, Guid taskId, CancellationToken ct = default) =>
        db.Tasks.IgnoreQueryFilters().Include(t => t.TaskLabels).FirstOrDefaultAsync(t => t.UserId == userId && t.Id == taskId, ct);

    public async Task<IReadOnlyList<TaskItem>> GetByIdsAsync(Guid userId, IEnumerable<Guid> taskIds, CancellationToken ct = default)
    {
        var ids = taskIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId && ids.Contains(t.Id))
            .ToListAsync(ct);
    }

    public Task<TaskItem?> GetByClientRequestIdAsync(Guid userId, Guid clientRequestId, CancellationToken ct = default) =>
        db.Tasks.Include(t => t.TaskLabels).FirstOrDefaultAsync(t => t.UserId == userId && t.ClientRequestId == clientRequestId, ct);

    public async Task<IReadOnlyList<TaskItem>> GetActiveByUserAsync(Guid userId, CancellationToken ct = default) =>
        await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId && t.Status == TaskItemStatus.Active)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TaskItem>> GetCompletedAsync(Guid userId, int limit, CancellationToken ct = default) =>
        await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId && t.Status == TaskItemStatus.Completed)
            .OrderByDescending(t => t.CompletedAtUtc)
            .Take(limit)
            .ToListAsync(ct);

    public Task<int> CountCompletedSinceAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken ct = default) =>
        db.Tasks.CountAsync(
            t => t.UserId == userId && t.Status == TaskItemStatus.Completed && t.CompletedAtUtc >= sinceUtc,
            ct);

    public async Task<IReadOnlyList<TaskItem>> GetByProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default) =>
        await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId && t.ProjectId == projectId && t.Status == TaskItemStatus.Active)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TaskItem>> GetByLabelAsync(Guid userId, Guid labelId, CancellationToken ct = default) =>
        await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId && t.Status == TaskItemStatus.Active && t.TaskLabels.Any(tl => tl.LabelId == labelId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TaskItem>> SearchAsync(Guid userId, string query, CancellationToken ct = default)
    {
        var pattern = $"%{query}%";
        return await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId &&
                        (EF.Functions.ILike(t.Title, pattern) || (t.Note != null && EF.Functions.ILike(t.Note, pattern))))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TaskItem>> GetAllForExportAsync(Guid userId, CancellationToken ct = default) =>
        await db.Tasks
            .Include(t => t.TaskLabels)
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task AddAsync(TaskItem task, CancellationToken ct = default) =>
        await db.Tasks.AddAsync(task, ct);
}

public sealed class UndoActionRepository(DoItDbContext db) : IUndoActionRepository
{
    public Task<UndoAction?> GetByIdAsync(Guid userId, Guid actionId, CancellationToken ct = default) =>
        db.UndoActions.FirstOrDefaultAsync(a => a.UserId == userId && a.Id == actionId, ct);

    public async Task AddAsync(UndoAction undoAction, CancellationToken ct = default) =>
        await db.UndoActions.AddAsync(undoAction, ct);
}

public sealed class RefreshTokenRepository(DoItDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == tokenHash, ct);

    public async Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default) =>
        await db.RefreshTokens.AddAsync(refreshToken, ct);

    public async Task RevokeAllForUserAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct = default)
    {
        var active = await db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .ToListAsync(ct);
        foreach (var token in active)
        {
            token.Revoke(nowUtc);
        }
    }
}
