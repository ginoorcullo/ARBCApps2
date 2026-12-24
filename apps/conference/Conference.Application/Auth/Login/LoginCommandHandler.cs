using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.Login;

/// <summary>
/// Signs a user in (research R6). Every refusal (unknown login, locked account, wrong password) returns the same
/// error and runs exactly one password check, so neither the message nor the time reveals whether an account
/// exists (FR-010).
/// </summary>
/// <param name="users">Account lookups.</param>
/// <param name="hasher">Checks passwords.</param>
/// <param name="sessionTokens">Issues the token pair.</param>
/// <param name="unitOfWork">Saves the changes.</param>
/// <param name="options">Session and lockout settings.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="securityLog">Records sign-in events.</param>
public sealed class LoginCommandHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    SessionTokenFactory sessionTokens,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider timeProvider,
    ISecurityEventLog securityLog) : IRequestHandler<LoginCommand, Result<AuthTokens>>
{
    // A real hash of a throwaway password, made once with the real hasher so checking it costs the same as checking
    // a real account. Racing threads may each build one; any of them works.
    private static string? _dummyHash;

    /// <inheritdoc />
    public async Task<Result<AuthTokens>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        User? user = await users.GetByLoginAsync(request.Login.Trim(), cancellationToken);

        if (user is null)
        {
            hasher.Verify(_dummyHash ??= hasher.Hash(Guid.NewGuid().ToString()), request.Password);
            securityLog.SignInFailed(null);
            return Result.Failure<AuthTokens>(AuthErrors.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            // Checked but ignored: a locked account must take as long as a wrong password.
            hasher.Verify(user.Details.Password, request.Password);
            securityLog.SignInFailed(user.Id);
            return Result.Failure<AuthTokens>(AuthErrors.InvalidCredentials);
        }

        if (!hasher.Verify(user.Details.Password, request.Password))
        {
            bool lockedNow = user.RecordFailedSignIn(now, options.MaxFailedSignIns, TimeSpan.FromMinutes(options.LockoutMinutes));
            Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
            securityLog.SignInFailed(user.Id);
            if (lockedNow)
            {
                securityLog.AccountLockedOut(user.Id);
            }

            return saved.IsFailure ? Result.Failure<AuthTokens>(saved.Error) : Result.Failure<AuthTokens>(AuthErrors.InvalidCredentials);
        }

        user.RecordSuccessfulSignIn();
        IssuedSession session = sessionTokens.Create(user, Guid.CreateVersion7(), SessionEnd(now));

        Result result = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<AuthTokens>(result.Error);
        }

        securityLog.SignInSucceeded(user.Id);
        return Result.Success(session.Tokens);
    }

    // Whole seconds: PostgreSQL stores microseconds, so a value with finer ticks would come back slightly
    // different after the first refresh, and the session end must never move (FR-013).
    private DateTimeOffset SessionEnd(DateTimeOffset now)
    {
        DateTimeOffset end = now.AddDays(options.SessionDays);
        return end.AddTicks(-(end.Ticks % TimeSpan.TicksPerSecond));
    }
}
