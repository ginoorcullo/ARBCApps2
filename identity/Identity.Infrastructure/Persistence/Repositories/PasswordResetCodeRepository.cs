using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IPasswordResetCodeRepository"/>. Loaded codes are tracked, so changes to them are saved.</summary>
/// <param name="context">The database context.</param>
public sealed class PasswordResetCodeRepository(IdentityDbContext context) : IPasswordResetCodeRepository
{
    /// <inheritdoc />
    public Task<PasswordResetCode?> GetByHashAsync(string codeHash, CancellationToken cancellationToken) =>
        context.PasswordResetCodes.SingleOrDefaultAsync(c => c.CodeHash == codeHash, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PasswordResetCode>> GetUsableByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await context.PasswordResetCodes
            .Where(c => c.UserId == userId && c.UsedAt == null && c.CancelledAt == null)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        // CreatedDate is a UTC DateTime set by the audit interceptor, so compare in UTC.
        DateTime sinceUtc = since.UtcDateTime;
        return context.PasswordResetCodes.CountAsync(
            c => c.UserId == userId && !c.RequestedByAdmin && c.CreatedDate >= sinceUtc, cancellationToken);
    }

    /// <inheritdoc />
    public void Add(PasswordResetCode code) => context.PasswordResetCodes.Add(code);
}
