using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IRefreshTokenRepository"/>. Loaded tokens are tracked, so changes to them are saved.</summary>
/// <param name="context">The database context.</param>
/// <param name="logger">Where a failed clean-up is written.</param>
public sealed partial class RefreshTokenRepository(IdentityDbContext context, ILogger<RefreshTokenRepository> logger)
    : IRefreshTokenRepository
{
    /// <inheritdoc />
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        context.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RefreshToken>> GetActiveBySessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        await context.RefreshTokens
            .Where(t => t.SessionId == sessionId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RefreshToken>> GetActiveByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await context.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.UsedAt == null)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task RemoveExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            // One DELETE in the database, without loading the tokens.
            await context.RefreshTokens.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            // The sign-in is already saved, so nothing here may make it fail. The next sign-in tries again.
            LogCleanUpFailed(exception);
        }
    }

    /// <inheritdoc />
    public void Add(RefreshToken token) => context.RefreshTokens.Add(token);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Removing expired refresh tokens failed. The next sign-in tries again.")]
    private partial void LogCleanUpFailed(Exception exception);
}
