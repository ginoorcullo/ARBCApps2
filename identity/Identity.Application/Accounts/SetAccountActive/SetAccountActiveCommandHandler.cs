using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.SetAccountActive;

/// <summary>
/// Turns an account off or on. Turning it off also ends every session and cancels the unused reset codes, unless that would
/// take away the last hub admin.
/// </summary>
/// <param name="users">Loads the account.</param>
/// <param name="hubAdmins">Protects the last hub admin.</param>
/// <param name="refreshTokens">Finds the sessions to end.</param>
/// <param name="resetCodes">Finds the codes to cancel.</param>
/// <param name="unitOfWork">Saves everything in one transaction.</param>
/// <param name="currentUser">The hub admin who does it.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records the change.</param>
public sealed class SetAccountActiveCommandHandler(
    IUserRepository users,
    HubAdminGuard hubAdmins,
    IRefreshTokenRepository refreshTokens,
    IPasswordResetCodeRepository resetCodes,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<SetAccountActiveCommand, Result<AccountDto>>
{
    /// <inheritdoc />
    public async Task<Result<AccountDto>> Handle(SetAccountActiveCommand request, CancellationToken cancellationToken)
    {
        // The validator already ran, so a missing value here is a mistake in the code, not user input.
        bool turnOn = request.IsActive
            ?? throw new InvalidOperationException("SetAccountActiveCommand reached its handler without a value.");

        User? user = await users.GetByIdAsync(request.AccountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AccountDto>(AccountErrors.NotFound);
        }

        if (user.IsActive == turnOn)
        {
            return Result.Success(AccountDto.From(user));
        }

        if (turnOn)
        {
            user.TurnOn();
        }
        else
        {
            Result turnedOff = await TurnOffAsync(user, cancellationToken);
            if (turnedOff.IsFailure)
            {
                return Result.Failure<AccountDto>(turnedOff.Error);
            }
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            // The person renewed their session at this very moment. That error is meant for them: it says that they must sign
            // in again, which would be wrong for the hub admin who is asking.
            return Result.Failure<AccountDto>(
                saved.Error == AuthErrors.InvalidRefreshToken ? AccountErrors.ChangedByOthers : saved.Error);
        }

        if (turnOn)
        {
            securityLog.AccountTurnedOn(user.Id, currentUser.UserId);
        }
        else
        {
            securityLog.AccountTurnedOff(user.Id, currentUser.UserId);
        }

        return Result.Success(AccountDto.From(user));
    }

    private async Task<Result> TurnOffAsync(User user, CancellationToken cancellationToken)
    {
        if (user.IsHubAdmin)
        {
            Result allowed = await hubAdmins.TakeAwayAsync(user, cancellationToken);
            if (allowed.IsFailure)
            {
                return allowed;
            }
        }

        user.TurnOff();

        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (RefreshToken token in await refreshTokens.GetActiveByUserAsync(user.Id, cancellationToken))
        {
            token.Revoke(now);
        }

        foreach (PasswordResetCode code in await resetCodes.GetUsableByUserAsync(user.Id, cancellationToken))
        {
            code.Cancel(now);
        }

        return Result.Success();
    }
}
