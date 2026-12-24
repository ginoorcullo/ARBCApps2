using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>In-memory refresh tokens.</summary>
public sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    /// <summary>The stored tokens (added ones included).</summary>
    public List<RefreshToken> Tokens { get; } = [];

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
    public void Add(RefreshToken token) => Tokens.Add(token);
}
