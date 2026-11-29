using System.Text.Json;
using DoIt.Domain;
using DoIt.Domain.Entities;
using DoIt.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DoIt.Infrastructure.Persistence;

public sealed class DoItDbContext(DbContextOptions<DoItDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<TaskLabel> TaskLabels => Set<TaskLabel>();
    public DbSet<UndoAction> UndoActions => Set<UndoAction>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var recurrenceConverter = new ValueConverter<RecurrenceRule?, string?>(
            v => v == null ? null : JsonSerializer.Serialize(v, jsonOptions),
            v => string.IsNullOrWhiteSpace(v) ? null : JsonSerializer.Deserialize<RecurrenceRule>(v, jsonOptions));
        var recurrenceComparer = new ValueComparer<RecurrenceRule?>(
            (a, b) => JsonSerializer.Serialize(a, jsonOptions) == JsonSerializer.Serialize(b, jsonOptions),
            v => v == null ? 0 : JsonSerializer.Serialize(v, jsonOptions).GetHashCode(),
            v => v == null ? null : JsonSerializer.Deserialize<RecurrenceRule>(JsonSerializer.Serialize(v, jsonOptions), jsonOptions));

        modelBuilder.Entity<User>(b =>
        {
            b.ToTable("users");
            b.HasKey(x => x.Id);
            b.Property(x => x.Email).HasMaxLength(320).IsRequired();
            b.Property(x => x.PasswordHash).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            b.Property(x => x.DefaultTimeZone).HasMaxLength(100).IsRequired();
            b.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Project>(b =>
        {
            b.ToTable("projects");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.ColorHex).HasMaxLength(16).IsRequired();
            b.HasQueryFilter(x => x.DeletedAtUtc == null);
            b.HasIndex(x => new { x.UserId, x.NormalizedName })
                .IsUnique()
                .HasFilter("\"DeletedAtUtc\" IS NULL");
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Label>(b =>
        {
            b.ToTable("labels");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(x => x.ColorHex).HasMaxLength(16).IsRequired();
            b.HasQueryFilter(x => x.DeletedAtUtc == null);
            b.HasIndex(x => new { x.UserId, x.NormalizedName })
                .IsUnique()
                .HasFilter("\"DeletedAtUtc\" IS NULL");
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskItem>(b =>
        {
            b.ToTable("tasks");
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(500).IsRequired();
            b.Property(x => x.Note).HasMaxLength(4000);
            b.Property(x => x.Priority).HasConversion<short>();
            b.Property(x => x.Status).HasConversion<short>();
            b.Property(x => x.DueDate).HasColumnType("date");
            b.Property(x => x.DueTime).HasColumnType("time");
            b.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
            b.Property(x => x.RecurrenceRule)
                .HasColumnType("jsonb")
                .HasConversion(recurrenceConverter, recurrenceComparer);

            b.HasQueryFilter(x => x.DeletedAtUtc == null);

            b.HasIndex(x => new { x.UserId, x.ClientRequestId })
                .IsUnique()
                .HasFilter("\"ClientRequestId\" IS NOT NULL");

            b.HasIndex(x => new { x.UserId, x.DueDate, x.DueAtUtc })
                .HasFilter("\"Status\" = 0 AND \"DeletedAtUtc\" IS NULL");

            b.HasIndex(x => new { x.UserId, x.ProjectId, x.Priority, x.DueDate })
                .HasFilter("\"Status\" = 0 AND \"DeletedAtUtc\" IS NULL");

            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            b.Navigation(x => x.TaskLabels).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<TaskLabel>(b =>
        {
            b.ToTable("task_labels");
            b.HasKey(x => new { x.TaskId, x.LabelId });
            b.HasOne<TaskItem>().WithMany(t => t.TaskLabels).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Label>().WithMany().HasForeignKey(x => x.LabelId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UndoAction>(b =>
        {
            b.ToTable("undo_actions");
            b.HasKey(x => x.Id);
            b.Property(x => x.ActionType).HasMaxLength(64).IsRequired();
            b.Property(x => x.SnapshotPayload).HasColumnType("jsonb").IsRequired();
            b.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => x.UserId);
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
