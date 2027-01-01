using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.ForgotPassword;

/// <summary>
/// Issues a one-time reset code and hands it to <see cref="IPasswordResetSender"/>. Every outcome (sent, unknown email,
/// account turned off, hourly limit reached, no way to deliver) returns success, so the response never tells a caller
/// whether an account exists. A new code cancels the older unused ones.
/// </summary>
/// <param name="users">Finds the account by email.</param>
/// <param name="resetCodes">Stores and counts codes.</param>
/// <param name="secretGenerator">Creates the code and its hash.</param>
/// <param name="sender">Delivers the plain code, where that is possible.</param>
/// <param name="unitOfWork">Saves the code.</param>
/// <param name="options">Code lifetime and hourly limit.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records the request.</param>
public sealed class ForgotPasswordCommandHandler(
    IUserRepository users,
    IPasswordResetCodeRepository resetCodes,
    ISecretGenerator secretGenerator,
    IPasswordResetSender sender,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<ForgotPasswordCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        User? user = await users.GetByEmailAsync(request.Email.Trim(), cancellationToken);
        securityLog.PasswordResetRequested(user?.Id);
        if (user is null || !user.IsActive)
        {
            return Result.Success();
        }

        // Anyone can request a code for any email. Without delivery, a request that stored one would only let a stranger
        // cancel the code a hub admin just handed over.
        if (!sender.CanDeliver)
        {
            return Result.Success();
        }

        // The limit stops someone from flooding a person's inbox; reaching it is still a silent success.
        int recent = await resetCodes.CountCreatedSinceAsync(user.Id, now.AddHours(-1), cancellationToken);
        if (recent >= options.MaxResetCodesPerHour)
        {
            return Result.Success();
        }

        foreach (PasswordResetCode older in await resetCodes.GetUsableByUserAsync(user.Id, cancellationToken))
        {
            older.Cancel(now);
        }

        GeneratedSecret secret = secretGenerator.Create();
        DateTimeOffset expiresAt = now.AddMinutes(options.ResetCodeMinutes);
        resetCodes.Add(PasswordResetCode.Issue(user.Id, secret.Hash, expiresAt, requestedByAdmin: false));

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Success();
        }

        // Sent only after the save, so a code that reaches the user always exists in the database.
        await sender.SendAsync(user.Email, secret.Value, expiresAt, cancellationToken);
        return Result.Success();
    }
}
