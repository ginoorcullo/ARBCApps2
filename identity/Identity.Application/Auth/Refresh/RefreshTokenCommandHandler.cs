using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.Refresh;

/// <summary>
/// Rotates a refresh token: the presented token is used up and a new pair is issued in the same session, with the same
/// session end. Presenting a token that was already used means someone copied it, so every token in that session is
/// revoked. Every refusal is the same <see cref="AuthErrors.InvalidRefreshToken"/>.
/// </summary>
/// <param name="refreshTokens">Refresh token lookups.</param>
/// <param name="users">Loads the user, so the new access token carries their current roles.</param>
/// <param name="secretGenerator">Hashes the presented token.</param>
/// <param name="sessionTokens">Issues the new pair.</param>
/// <param name="unitOfWork">Saves; returns <see cref="AuthErrors.InvalidRefreshToken"/> when two requests use the same token at once.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records reuse.</param>
public sealed class RefreshTokenCommandHandler(
    IRefreshTokenRepository refreshTokens,
    IUserRepository users,
    ISecretGenerator secretGenerator,
    SessionTokenFactory sessionTokens,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<RefreshTokenCommand, Result<AuthTokens>>
{
    /// <inheritdoc />
    public async Task<Result<AuthTokens>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        RefreshToken? presented = await refreshTokens.GetByHashAsync(secretGenerator.Hash(request.RefreshToken), cancellationToken);
        if (presented is null)
        {
            return Result.Failure<AuthTokens>(AuthErrors.InvalidRefreshToken);
        }

        if (presented.WasUsed)
        {
            await EndSessionAsync(presented, now, cancellationToken);
            return Result.Failure<AuthTokens>(AuthErrors.InvalidRefreshToken);
        }

        if (!presented.IsUsable(now))
        {
            return Result.Failure<AuthTokens>(AuthErrors.InvalidRefreshToken);
        }

        User? user = await users.GetByIdAsync(presented.UserId, cancellationToken);

        // A lockout doesn't end a session: it stops someone guessing the password, and whoever has this token already
        // signed in. Turning the account off does.
        if (user is null || !user.IsActive)
        {
            return Result.Failure<AuthTokens>(AuthErrors.InvalidRefreshToken);
        }

        // Same session id and the same absolute end: refreshing never makes a session last longer.
        IssuedSession issued = sessionTokens.Create(user, presented.SessionId, presented.ExpiresAt);
        Result used = presented.Use(now, issued.RefreshTokenId);
        if (used.IsFailure)
        {
            return Result.Failure<AuthTokens>(used.Error);
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        return saved.IsFailure ? Result.Failure<AuthTokens>(saved.Error) : Result.Success(issued.Tokens);
    }

    private async Task EndSessionAsync(RefreshToken reused, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlyList<RefreshToken> active = await refreshTokens.GetActiveBySessionAsync(reused.SessionId, cancellationToken);
        foreach (RefreshToken token in active)
        {
            token.Revoke(now);
        }

        if (active.Count > 0)
        {
            // The answer is a refusal either way. A failed save here only means another request changed the
            // session at the same moment, and a later reuse attempt will revoke it again.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        securityLog.RefreshTokenReuseDetected(reused.UserId, reused.SessionId);
    }
}
