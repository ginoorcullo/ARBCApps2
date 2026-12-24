using Conference.Application.Abstractions;
using Conference.Application.Auth;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>One set of connected fakes, so each handler test builds its handler from the same parts.</summary>
public sealed class AuthTestContext
{
    /// <summary>Creates the fakes with default settings.</summary>
    public AuthTestContext()
    {
        UserQueries = new FakeUserQueries(Users);
        ResetCodes = new FakePasswordResetCodeRepository(Time);
        AccessTokens = new FakeAccessTokenIssuer(Time);
        SessionTokens = new SessionTokenFactory(AccessTokens, Secrets, RefreshTokens);
    }

    /// <summary>The clock.</summary>
    public FixedTimeProvider Time { get; } = new();

    /// <summary>The users.</summary>
    public FakeUserRepository Users { get; } = new();

    /// <summary>Profile queries over <see cref="Users"/>.</summary>
    public FakeUserQueries UserQueries { get; }

    /// <summary>The refresh tokens.</summary>
    public FakeRefreshTokenRepository RefreshTokens { get; } = new();

    /// <summary>The password reset codes.</summary>
    public FakePasswordResetCodeRepository ResetCodes { get; }

    /// <summary>Where reset codes are "delivered".</summary>
    public FakePasswordResetSender ResetSender { get; } = new();

    /// <summary>The unit of work.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>The password hasher.</summary>
    public FakePasswordHasher Hasher { get; } = new();

    /// <summary>The secret generator.</summary>
    public FakeSecretGenerator Secrets { get; } = new();

    /// <summary>The access token issuer.</summary>
    public FakeAccessTokenIssuer AccessTokens { get; }

    /// <summary>The token pair factory.</summary>
    public SessionTokenFactory SessionTokens { get; }

    /// <summary>The security event log.</summary>
    public FakeSecurityEventLog SecurityLog { get; } = new();

    /// <summary>The current user (nobody, until a test signs someone in).</summary>
    public FakeCurrentUser CurrentUser { get; } = new();

    /// <summary>The default Auth settings.</summary>
    public AuthOptions Options { get; } = new();

    /// <summary>Adds a user whose password is <paramref name="password"/>.</summary>
    /// <param name="username">The username; the email is "&lt;username&gt;@example.com".</param>
    /// <param name="password">The plain password.</param>
    /// <param name="accessId">The access level.</param>
    /// <returns>The user.</returns>
    public User AddUser(string username = "ana", string password = "correct-password", AccessId accessId = AccessId.Host)
    {
        User user = User.Create("Ana", "Reyes", $"{username}@example.com", username, accessId, Hasher.Hash(password)).Value;
        Users.Add(user);
        return user;
    }
}
