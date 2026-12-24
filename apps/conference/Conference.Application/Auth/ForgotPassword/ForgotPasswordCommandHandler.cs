using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.ForgotPassword;

/// <summary>
/// Issues a one-time reset code and hands it to <see cref="IPasswordResetSender"/> (research R7). Every outcome
/// (sent, unknown email, hourly limit reached) returns success, so the response never tells a caller whether an
/// account exists (FR-022). A new code cancels the older unused ones (FR-024).
/// </summary>
/// <param name="users">Finds the account by email.</param>
/// <param name="resetCodes">Stores and counts codes.</param>
/// <param name="secretGenerator">Creates the code and its hash.</param>
/// <param name="sender">Delivers the plain code.</param>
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
        if (user is null)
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
        resetCodes.Add(PasswordResetCode.Issue(user.Id, secret.Hash, expiresAt));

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
