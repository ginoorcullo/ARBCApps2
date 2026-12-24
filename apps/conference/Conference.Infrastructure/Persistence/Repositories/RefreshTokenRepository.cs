using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IRefreshTokenRepository"/>. Loaded tokens are tracked, so changes to them are saved.</summary>
/// <param name="context">The database context.</param>
public sealed class RefreshTokenRepository(ConferenceDbContext context) : IRefreshTokenRepository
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
    public void Add(RefreshToken token) => context.RefreshTokens.Add(token);
}
