using Conference.Domain.Questions;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// The EF Core unit of work for the Conference Ask Us database.
/// </summary>
/// <param name="options">The configured context options (provider, connection, interceptors).</param>
public sealed class ConferenceDbContext(DbContextOptions<ConferenceDbContext> options) : DbContext(options)
{
    /// <summary>Question statuses (reference data).</summary>
    public DbSet<QuestionStatus> QuestionStatuses => Set<QuestionStatus>();

    /// <summary>Submitted questions (the pool).</summary>
    public DbSet<QuestionPool> Questions => Set<QuestionPool>();

    /// <summary>Queue entries, active and historical.</summary>
    public DbSet<QuestionQueue> QueueEntries => Set<QuestionQueue>();

    /// <summary>The single queue-state row: queue version and display switch.</summary>
    public DbSet<QueueState> QueueState => Set<QueueState>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConferenceDbContext).Assembly);
}
