using Conference.Application.Abstractions.Persistence;
using Conference.Application.Display;
using Conference.Application.Questions;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>Read-only question queries, projected straight to DTOs (no tracking, no audit columns read).</summary>
/// <param name="context">The database context.</param>
public sealed class QuestionQueries(ConferenceDbContext context) : IQuestionQueries
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<QuestionDto>> ListAsync(QuestionStatusId? status, CancellationToken cancellationToken)
    {
        IQueryable<QuestionPool> questions = context.Questions.AsNoTracking();
        questions = status is QuestionStatusId only
            ? questions.Where(q => q.QuestionStatusId == only)
            : questions.Where(q => q.QuestionStatusId != QuestionStatusId.Rejected);

        // Sort on the entity, then project: EF can't translate an ORDER BY on the members of a record built with a
        // constructor inside the query.
        IOrderedQueryable<QuestionPool> ordered = questions
            .OrderBy(q => q.QuestionStatusId == QuestionStatusId.InQueue ? 0
                : q.QuestionStatusId == QuestionStatusId.Waiting ? 1
                : q.QuestionStatusId == QuestionStatusId.Done ? 2
                : 3)
            .ThenBy(q => q.QueueEntries.Where(e => e.IsActive).Select(e => e.Priority).FirstOrDefault())
            .ThenBy(q => q.CreatedDate)
            .ThenBy(q => q.Id);

        List<QuestionRow> rows = await Project(ordered).ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<QuestionDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        QuestionRow? row = await Project(context.Questions.AsNoTracking().Where(q => q.Id == id))
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row);
    }

    /// <inheritdoc />
    public async Task<DisplayDto> GetDisplayAsync(CancellationToken cancellationToken)
    {
        DisplaySwitchDto displaySwitch = await GetSwitchAsync(cancellationToken);
        if (!displaySwitch.IsLive)
        {
            return DisplayDto.NotShowing(isLive: false);
        }

        // Only the text and the asker leave the database: the screen needs nothing else (FR-023). The church never
        // goes to the display (feature 013, FR-010).
        DisplayDto? current = await context.Questions
            .AsNoTracking()
            .Where(q => q.QuestionStatusId == QuestionStatusId.InQueue
                && q.QueueEntries.Any(e => e.IsActive && e.Priority == 1))
            .Select(q => new DisplayDto(true, true, q.Question, q.AskedBy))
            .SingleOrDefaultAsync(cancellationToken);

        // Live with an empty queue still says Live, so the venue display can tell it from Off (feature 009, R2).
        return current ?? DisplayDto.NotShowing(isLive: true);
    }

    /// <inheritdoc />
    public async Task<DisplaySwitchDto> GetSwitchAsync(CancellationToken cancellationToken)
    {
        bool isLive = await context.QueueState
            .AsNoTracking()
            .Where(s => s.Id == QueueState.SingletonId)
            .Select(s => s.IsDisplayLive)
            .SingleAsync(cancellationToken);

        return new DisplaySwitchDto(isLive);
    }

    /// <inheritdoc />
    public async Task<QueueDto> GetQueueAsync(int maxActive, CancellationToken cancellationToken)
    {
        // Read the version before the questions: if the queue changes in between, the host's save carries an old
        // version and is refused, rather than a new version hiding an old list.
        QueueStateRow state = await context.QueueState
            .AsNoTracking()
            .Where(s => s.Id == QueueState.SingletonId)
            .Select(s => new QueueStateRow(s.Version, s.IsDisplayLive))
            .SingleAsync(cancellationToken);

        IReadOnlyList<QuestionDto> questions = await ListAsync(QuestionStatusId.InQueue, cancellationToken);
        return new QueueDto(state.Version, state.IsDisplayLive, maxActive, questions);
    }

    // Position comes from the active queue entry; it is null for questions that aren't In Queue.
    private static IQueryable<QuestionRow> Project(IQueryable<QuestionPool> questions) =>
        questions.Select(q => new QuestionRow(
            q.Id,
            q.Question,
            q.AskedBy,
            q.OtherDetails.Church,
            q.QuestionStatusId,
            q.CreatedDate,
            q.QueueEntries.Where(e => e.IsActive).Select(e => e.Priority).FirstOrDefault()));

    // The status name is built in memory, because EF can't translate the enum's ToString() to SQL.
    private static QuestionDto ToDto(QuestionRow row) =>
        new(row.Id, row.Question, row.AskedBy, row.Church, row.StatusId.ToString(), row.SubmittedAt, row.Position);

    private sealed record QueueStateRow(int Version, bool IsDisplayLive);

    private sealed record QuestionRow(
        int Id,
        string Question,
        string? AskedBy,
        string? Church,
        QuestionStatusId StatusId,
        DateTime SubmittedAt,
        int? Position);
}
