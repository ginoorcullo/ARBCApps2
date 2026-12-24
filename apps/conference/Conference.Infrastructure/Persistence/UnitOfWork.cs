using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// Saves through the EF Core context (one transaction per save) and turns the expected database failures into
/// <see cref="Result"/> failures:
/// <list type="bullet">
/// <item>a duplicate email or username (feature 004, research R8);</item>
/// <item>a concurrency conflict, mapped by which entity conflicted (feature 005, research R4);</item>
/// <item>a duplicate active queue position caught by the deferred constraint (feature 005, research R2).</item>
/// </list>
/// Anything else is unexpected and is rethrown.
/// </summary>
/// <param name="context">The database context.</param>
public sealed class UnitOfWork(ConferenceDbContext context) : IUnitOfWork
{
    // Names EF Core generated for the unique indexes in the AddUsers migration.
    private const string EmailIndex = "IX_User_Email";
    private const string UsernameIndex = "IX_User_Username";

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
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmailIndex or UsernameIndex,
        } postgres)
        {
            // Two signups with the same email or username at the same moment: the index is the real guard.
            return Result.Failure(postgres.ConstraintName == EmailIndex ? AuthErrors.EmailInUse : AuthErrors.UsernameTaken);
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
        RefreshToken => AuthErrors.InvalidRefreshToken,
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
