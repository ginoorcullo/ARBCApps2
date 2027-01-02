using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Domain;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// Saves through the EF Core context (one transaction per save) and turns the expected database failures into
/// <see cref="Result"/> failures:
/// <list type="bullet">
/// <item>a concurrency conflict, mapped by which entity conflicted (feature 005, research R4);</item>
/// <item>a duplicate active queue position caught by the deferred constraint (feature 005, research R2).</item>
/// </list>
/// Anything else is unexpected and is rethrown.
/// </summary>
/// <param name="context">The database context.</param>
public sealed class UnitOfWork(ConferenceDbContext context) : IUnitOfWork
{
    // Added with raw SQL in the AddQueueState migration.
    private const string QueuePriorityConstraint = "EX_QuestionQueue_Priority_Active";

    /// <inheritdoc />
    public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Two requests loaded the same row and both changed it; the one that saved second lands here.
            Error? error = exception.Entries.Count == 0 ? null : ConflictError(exception.Entries[0].Entity);
            if (error is null)
            {
                throw;
            }

            return Result.Failure(error);
        }
        catch (DbUpdateException exception) when (IsQueuePriorityViolation(exception.InnerException))
        {
            // Checked when a statement runs, if the constraint was set IMMEDIATE (tests do this).
            return Result.Failure(QuestionErrors.QueueChanged);
        }
        catch (PostgresException exception) when (IsQueuePriorityViolation(exception))
        {
            // The constraint is deferred, so normally it fails at commit, and EF Core doesn't wrap commit failures
            // in DbUpdateException. QueueState makes this unreachable in practice; it is a safety net (research R2).
            return Result.Failure(QuestionErrors.QueueChanged);
        }
    }

    private static Error? ConflictError(object entity) => entity switch
    {
        QueueState => QuestionErrors.QueueChanged,
        QuestionPool => QuestionErrors.ChangedByOthers,
        _ => null,
    };

    private static bool IsQueuePriorityViolation(Exception? exception) =>
        exception is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: QueuePriorityConstraint,
        };
}
