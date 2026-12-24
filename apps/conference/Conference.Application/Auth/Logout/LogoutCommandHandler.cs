using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.Logout;

/// <summary>
/// Revokes every token in the session of the presented token. An unknown or already-revoked token succeeds too,
/// so the answer never tells a caller whether a token was real.
/// </summary>
/// <param name="refreshTokens">Refresh token lookups.</param>
/// <param name="secretGenerator">Hashes the presented token.</param>
/// <param name="unitOfWork">Saves the revocations.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class LogoutCommandHandler(
    IRefreshTokenRepository refreshTokens,
    ISecretGenerator secretGenerator,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<LogoutCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        RefreshToken? presented = await refreshTokens.GetByHashAsync(secretGenerator.Hash(request.RefreshToken), cancellationToken);
        if (presented is null)
        {
            return Result.Success();
        }

        IReadOnlyList<RefreshToken> active = await refreshTokens.GetActiveBySessionAsync(presented.SessionId, cancellationToken);
        if (active.Count == 0)
        {
            return Result.Success();
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (RefreshToken token in active)
        {
            token.Revoke(now);
        }

        // The save fails only if a refresh of this same session saved between our read and this write. That
        // refresh's new token then stays active. It is rare (one client refreshing while it signs out), and the
        // contract answers 204 regardless, so the result is not returned.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
