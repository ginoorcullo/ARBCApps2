using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IQuestionRepository"/>.</summary>
/// <param name="context">The database context.</param>
public sealed class QuestionRepository(ConferenceDbContext context) : IQuestionRepository
{
    /// <inheritdoc />
    public Task<QuestionPool?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        context.Questions.Include(q => q.QueueEntries).SingleOrDefaultAsync(q => q.Id == id, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<QuestionPool>> GetQueuedAsync(CancellationToken cancellationToken) =>
        await context.Questions
            .Include(q => q.QueueEntries)
            .Where(q => q.QuestionStatusId == QuestionStatusId.InQueue)
            .OrderBy(q => q.QueueEntries.Where(e => e.IsActive).Select(e => e.Priority).FirstOrDefault())
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public void Add(QuestionPool question) => context.Questions.Add(question);
}
