using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.ChangePassword;

/// <summary>
/// Changes the signed-in user's password. A wrong current password counts toward the lockout like a failed
/// sign-in, so a stolen access token can't be used to guess the password. On success every other session ends;
/// the caller's own session keeps working.
/// </summary>
/// <param name="users">Loads the user.</param>
/// <param name="refreshTokens">Finds the tokens of the other sessions.</param>
/// <param name="hasher">Checks and hashes passwords.</param>
/// <param name="unitOfWork">Saves the changes.</param>
/// <param name="currentUser">The signed-in user and their session.</param>
/// <param name="options">Lockout settings.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records the change and any lockout.</param>
public sealed class ChangePasswordCommandHandler(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    AuthOptions options,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<ChangePasswordCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        User? user = await users.GetByIdAsync(currentUser.UserId, cancellationToken);

        // An access token outlives its account by up to 15 minutes, so the account may have been turned off since.
        if (user is null || !user.IsActive)
        {
            return Result.Failure(AuthErrors.UserNotFound);
        }

        // The caller is signed in, so saying "locked" reveals nothing they don't already know.
        if (user.IsLockedOut(now))
        {
            return Result.Failure(AuthErrors.AccountLocked);
        }

        if (!hasher.Verify(user.Details.Password, request.CurrentPassword))
        {
            bool lockedNow = user.RecordFailedSignIn(now, options.MaxFailedSignIns, TimeSpan.FromMinutes(options.LockoutMinutes));
            Result failureSaved = await unitOfWork.SaveChangesAsync(cancellationToken);
            if (lockedNow)
            {
                securityLog.AccountLockedOut(user.Id);
            }

            return failureSaved.IsFailure ? failureSaved : Result.Failure(AuthErrors.CurrentPasswordIncorrect);
        }

        if (hasher.Verify(user.Details.Password, request.NewPassword))
        {
            return Result.Failure(AuthErrors.PasswordUnchanged);
        }

        Result changed = user.ChangePasswordHash(hasher.Hash(request.NewPassword));
        if (changed.IsFailure)
        {
            return changed;
        }

        user.RecordSuccessfulSignIn();
        foreach (RefreshToken token in await refreshTokens.GetActiveByUserAsync(user.Id, cancellationToken))
        {
            if (token.SessionId != currentUser.SessionId)
            {
                token.Revoke(now);
            }
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        securityLog.PasswordChanged(user.Id);
        return Result.Success();
    }
}
