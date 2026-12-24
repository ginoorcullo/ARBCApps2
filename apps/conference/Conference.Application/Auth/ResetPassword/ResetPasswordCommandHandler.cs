using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.ResetPassword;

/// <summary>
/// Uses a reset code to set a new password. Every session of the user ends, because whoever knew the old
/// password may still be signed in, and the lockout is cleared (FR-025). Any bad code gives one error (FR-026).
/// </summary>
/// <param name="resetCodes">Finds the code.</param>
/// <param name="users">Loads the user.</param>
/// <param name="refreshTokens">Finds the sessions to end.</param>
/// <param name="secretGenerator">Hashes the presented code.</param>
/// <param name="hasher">Hashes the new password.</param>
/// <param name="unitOfWork">Saves everything in one transaction.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records the reset.</param>
public sealed class ResetPasswordCommandHandler(
    IPasswordResetCodeRepository resetCodes,
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    ISecretGenerator secretGenerator,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<ResetPasswordCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        PasswordResetCode? code = await resetCodes.GetByHashAsync(secretGenerator.Hash(request.Code), cancellationToken);
        if (code is null)
        {
            return Result.Failure(AuthErrors.InvalidResetCode);
        }

        Result used = code.Use(now);
        if (used.IsFailure)
        {
            return used;
        }

        // Codes are deleted with their user (cascade), so a missing user is only possible in a race with a delete.
        User? user = await users.GetByIdAsync(code.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.InvalidResetCode);
        }

        Result changed = user.ChangePasswordHash(hasher.Hash(request.NewPassword));
        if (changed.IsFailure)
        {
            return changed;
        }

        user.ClearLockout();
        foreach (RefreshToken token in await refreshTokens.GetActiveByUserAsync(user.Id, cancellationToken))
        {
            token.Revoke(now);
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        securityLog.PasswordResetCompleted(user.Id);
        return Result.Success();
    }
}
