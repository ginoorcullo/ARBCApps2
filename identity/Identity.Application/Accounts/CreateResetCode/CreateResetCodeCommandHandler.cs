using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.CreateResetCode;

/// <summary>
/// Creates the code and cancels the older unused ones. The hourly limit doesn't apply: it stops strangers from sending codes
/// to someone, and a hub admin isn't one.
/// </summary>
/// <param name="users">Loads the account.</param>
/// <param name="resetCodes">Stores the code.</param>
/// <param name="secretGenerator">Creates the code and its hash.</param>
/// <param name="unitOfWork">Saves the code.</param>
/// <param name="options">How long the code works.</param>
/// <param name="currentUser">The hub admin who creates it.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records that a code was created, never the code itself.</param>
public sealed class CreateResetCodeCommandHandler(
    IUserRepository users,
    IPasswordResetCodeRepository resetCodes,
    ISecretGenerator secretGenerator,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<CreateResetCodeCommand, Result<ResetCodeDto>>
{
    /// <inheritdoc />
    public async Task<Result<ResetCodeDto>> Handle(CreateResetCodeCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetByIdAsync(request.AccountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<ResetCodeDto>(AccountErrors.NotFound);
        }

        if (!user.IsActive)
        {
            return Result.Failure<ResetCodeDto>(AccountErrors.TurnedOff);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (PasswordResetCode older in await resetCodes.GetUsableByUserAsync(user.Id, cancellationToken))
        {
            older.Cancel(now);
        }

        GeneratedSecret secret = secretGenerator.Create();
        DateTimeOffset expiresAt = now.AddMinutes(options.ResetCodeMinutes);
        resetCodes.Add(PasswordResetCode.Issue(user.Id, secret.Hash, expiresAt, requestedByAdmin: true));

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<ResetCodeDto>(saved.Error);
        }

        securityLog.ResetCodeCreated(user.Id, currentUser.UserId);
        return Result.Success(new ResetCodeDto(secret.Value, expiresAt));
    }
}
