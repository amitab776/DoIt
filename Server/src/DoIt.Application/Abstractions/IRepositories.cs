using DoIt.Domain.Entities;

namespace DoIt.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task<bool> AnyUsersAsync(CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
}

public interface IProjectRepository
{
    Task<IReadOnlyList<Project>> GetAllByUserAsync(Guid userId, CancellationToken ct = default);
    Task<Project?> GetByIdAsync(Guid userId, Guid projectId, CancellationToken ct = default);
    Task<Project?> GetInboxAsync(Guid userId, CancellationToken ct = default);
    Task<Project?> GetByNormalizedNameAsync(Guid userId, string normalizedName, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, int>> GetActiveTaskCountsAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(Project project, CancellationToken ct = default);
}

public interface ILabelRepository
{
    Task<IReadOnlyList<Label>> GetAllByUserAsync(Guid userId, CancellationToken ct = default);
    Task<Label?> GetByIdAsync(Guid userId, Guid labelId, CancellationToken ct = default);
    Task<IReadOnlyList<Label>> GetByIdsAsync(Guid userId, IEnumerable<Guid> labelIds, CancellationToken ct = default);
    Task<IReadOnlyList<Label>> GetByNormalizedNamesAsync(Guid userId, IEnumerable<string> normalizedNames, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, int>> GetActiveTaskCountsAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(Label label, CancellationToken ct = default);
}

public interface ITaskRepository
{
    Task<TaskItem?> GetByIdAsync(Guid userId, Guid taskId, CancellationToken ct = default);
    Task<TaskItem?> GetByIdIncludingDeletedAsync(Guid userId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetByIdsAsync(Guid userId, IEnumerable<Guid> taskIds, CancellationToken ct = default);
    Task<TaskItem?> GetByClientRequestIdAsync(Guid userId, Guid clientRequestId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetActiveByUserAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetCompletedAsync(Guid userId, int limit, CancellationToken ct = default);
    Task<int> CountCompletedSinceAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetByProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetByLabelAsync(Guid userId, Guid labelId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> SearchAsync(Guid userId, string query, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetAllForExportAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(TaskItem task, CancellationToken ct = default);
}

public interface IUndoActionRepository
{
    Task<UndoAction?> GetByIdAsync(Guid userId, Guid actionId, CancellationToken ct = default);
    Task AddAsync(UndoAction undoAction, CancellationToken ct = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
}

public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string providedPassword);
}

public interface ITokenService
{
    int AccessTokenExpirySeconds { get; }
    int RefreshTokenExpiryDays { get; }
    string CreateAccessToken(User user);
    string GenerateRefreshToken();
    string HashRefreshToken(string rawToken);
}
