using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Domain;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Saves through the EF Core context (one transaction per save) and turns the expected database failures into
/// <see cref="Result"/> failures:
/// <list type="bullet">
/// <item>a duplicate email or username;</item>
/// <item>a refresh token that another request used at the same moment;</item>
/// <item>a hub admin taken away, or the same person's role changed, by another request at the same moment.</item>
/// </list>
/// Anything else is unexpected and is rethrown.
/// </summary>
/// <param name="context">The database context.</param>
public sealed class UnitOfWork(IdentityDbContext context) : IUnitOfWork
{
    // Names EF Core generated for the unique indexes, and for the key of a person's role, in the InitialCreate migration.
    private const string EmailIndex = "IX_User_Email";
    private const string UsernameIndex = "IX_User_Username";
    private const string RoleKey = "PK_UserAppRole";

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
        catch (DbUpdateException exception)
        {
            // Two requests added the same email, username or role at the same moment: the unique index is the real guard.
            Error? error = DuplicateError(exception);
            if (error is null)
            {
                throw;
            }

            return Result.Failure(error);
        }
    }

    private static Error? ConflictError(object entity) => entity switch
    {
        RefreshToken => AuthErrors.InvalidRefreshToken,
        App or UserAppRole => AccountErrors.ChangedByOthers,
        _ => null,
    };

    private static Error? DuplicateError(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
            ? postgres.ConstraintName switch
            {
                EmailIndex => AuthErrors.EmailInUse,
                UsernameIndex => AuthErrors.UsernameTaken,
                RoleKey => AccountErrors.ChangedByOthers,
                _ => null,
            }
            : null;
}
