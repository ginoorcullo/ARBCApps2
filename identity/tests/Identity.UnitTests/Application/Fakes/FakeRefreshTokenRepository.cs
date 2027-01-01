using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>In-memory refresh tokens.</summary>
public sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    /// <summary>The stored tokens (added ones included).</summary>
    public List<RefreshToken> Tokens { get; } = [];

    /// <summary>Runs at the start of each clean-up, so a test can see what had already happened.</summary>
    public Action? OnRemoveExpired { get; set; }

    /// <inheritdoc />
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(Tokens.SingleOrDefault(token => token.TokenHash == tokenHash));

    /// <inheritdoc />
    public Task<IReadOnlyList<RefreshToken>> GetActiveBySessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RefreshToken>>(
            Tokens.Where(token => token.SessionId == sessionId && token.RevokedAt is null).ToList());

    /// <inheritdoc />
    public Task<IReadOnlyList<RefreshToken>> GetActiveByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RefreshToken>>(
            Tokens.Where(token => token.UserId == userId && token.RevokedAt is null && token.UsedAt is null).ToList());

    /// <inheritdoc />
    public Task RemoveExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        OnRemoveExpired?.Invoke();
        Tokens.RemoveAll(token => token.ExpiresAt <= now);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Add(RefreshToken token) => Tokens.Add(token);
}
