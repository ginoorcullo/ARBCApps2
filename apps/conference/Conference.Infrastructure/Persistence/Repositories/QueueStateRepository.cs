using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Questions;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IQueueStateRepository"/>.</summary>
/// <param name="context">The database context.</param>
public sealed class QueueStateRepository(ConferenceDbContext context) : IQueueStateRepository
{
    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The seeded row is missing: the database isn't migrated.</exception>
    public async Task<QueueState> GetAsync(CancellationToken cancellationToken) =>
        await context.QueueState.SingleOrDefaultAsync(s => s.Id == QueueState.SingletonId, cancellationToken)
        ?? throw new InvalidOperationException("The question.QueueState row is missing. Apply the AddQueueState migration.");
}
