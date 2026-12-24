using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// The EF Core unit of work for the Conference Ask Us database.
/// </summary>
/// <param name="options">The configured context options (provider, connection, interceptors).</param>
public sealed class ConferenceDbContext(DbContextOptions<ConferenceDbContext> options) : DbContext(options)
{
    /// <summary>Access levels (reference data).</summary>
    public DbSet<Access> Access => Set<Access>();

    /// <summary>Question statuses (reference data).</summary>
    public DbSet<QuestionStatus> QuestionStatuses => Set<QuestionStatus>();

    /// <summary>User accounts.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>Users' sign-in details (password hashes).</summary>
    public DbSet<UserDetails> UserDetails => Set<UserDetails>();

    /// <summary>Issued refresh tokens (hashes only), grouped into sessions.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Issued password reset codes (hashes only).</summary>
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

    /// <summary>Submitted questions (the pool).</summary>
    public DbSet<QuestionPool> Questions => Set<QuestionPool>();

    /// <summary>Queue entries, active and historical.</summary>
    public DbSet<QuestionQueue> QueueEntries => Set<QuestionQueue>();

    /// <summary>The single queue-state row: queue version and display switch.</summary>
    public DbSet<QueueState> QueueState => Set<QueueState>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // "ks-level2" compares letters but not case, so "Ana" and "ana" are equal in unique indexes.
        modelBuilder.HasCollation(Collations.CaseInsensitive, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConferenceDbContext).Assembly);
    }
}
