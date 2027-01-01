using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Domain;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Saves through the EF Core context (one transaction per save) and turns the expected database failures into
/// <see cref="Result"/> failures:
/// <list type="bullet">
/// <item>a duplicate email or username;</item>
/// <item>a refresh token that another request used at the same moment.</item>
/// </list>
/// Anything else is unexpected and is rethrown.
/// </summary>
/// <param name="context">The database context.</param>
public sealed class UnitOfWork(IdentityDbContext context) : IUnitOfWork
{
    // Names EF Core generated for the unique indexes in the InitialCreate migration.
    private const string EmailIndex = "IX_User_Email";
    private const string UsernameIndex = "IX_User_Username";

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
            // Two new accounts with the same email or username at the same moment: the index is the real guard.
            return Result.Failure(postgres.ConstraintName == EmailIndex ? AuthErrors.EmailInUse : AuthErrors.UsernameTaken);
        }
    }

    private static Error? ConflictError(object entity) => entity switch
    {
        RefreshToken => AuthErrors.InvalidRefreshToken,
        _ => null,
    };
}
