namespace DoIt.Domain.Entities;

public sealed class User
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string DefaultTimeZone { get; private set; } = "UTC";
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private User() { }

    public User(Guid id, string email, string passwordHash, string displayName, string defaultTimeZone, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        DisplayName = displayName.Trim();
        DefaultTimeZone = string.IsNullOrWhiteSpace(defaultTimeZone) ? "UTC" : defaultTimeZone.Trim();
        CreatedAtUtc = createdAtUtc;
    }

    public void UpdatePreferences(string? displayName, string? defaultTimeZone)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            DisplayName = displayName.Trim();
        if (!string.IsNullOrWhiteSpace(defaultTimeZone))
            DefaultTimeZone = defaultTimeZone.Trim();
    }
}

public sealed class Project
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string ColorHex { get; private set; } = "#4F6D7A";
    public bool IsInbox { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }

    private Project() { }

    public Project(Guid id, Guid userId, string name, string colorHex = "#4F6D7A", bool isInbox = false, int sortOrder = 0)
    {
        Id = id;
        UserId = userId;
        Name = name.Trim();
        NormalizedName = Name.ToLowerInvariant();
        ColorHex = colorHex;
        IsInbox = isInbox;
        SortOrder = sortOrder;
    }

    public void Rename(string name, string? colorHex = null)
    {
        Name = name.Trim();
        NormalizedName = Name.ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(colorHex))
            ColorHex = colorHex.Trim();
    }

    public void SoftDelete(DateTimeOffset nowUtc) => DeletedAtUtc = nowUtc;
}

public sealed class Label
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string ColorHex { get; private set; } = "#6B7280";
    public DateTimeOffset? DeletedAtUtc { get; private set; }

    private Label() { }

    public Label(Guid id, Guid userId, string name, string colorHex = "#6B7280")
    {
        Id = id;
        UserId = userId;
        Name = name.Trim();
        NormalizedName = Name.ToLowerInvariant();
        ColorHex = colorHex;
    }

    public void Rename(string name, string? colorHex = null)
    {
        Name = name.Trim();
        NormalizedName = Name.ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(colorHex))
            ColorHex = colorHex.Trim();
    }

    public void SoftDelete(DateTimeOffset nowUtc) => DeletedAtUtc = nowUtc;
}

public sealed class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    private RefreshToken() { }

    public RefreshToken(Guid id, Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset createdAtUtc)
    {
        Id = id;
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public bool IsActive(DateTimeOffset nowUtc) => RevokedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void Revoke(DateTimeOffset nowUtc, string? replacedByTokenHash = null)
    {
        RevokedAtUtc = nowUtc;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
