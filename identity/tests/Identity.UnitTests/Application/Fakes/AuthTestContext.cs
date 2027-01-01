using Identity.Application.Abstractions;
using Identity.Application.Accounts;
using Identity.Application.Auth;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>One set of connected fakes, so each handler test builds its handler from the same parts.</summary>
public sealed class AuthTestContext
{
    /// <summary>Creates the fakes with default settings.</summary>
    public AuthTestContext()
    {
        AccountQueries = new FakeAccountQueries(Users);
        AppQueries = new FakeAppQueries(Apps);
        HubAdmins = new HubAdminGuard(Apps, Users);
        ResetCodes = new FakePasswordResetCodeRepository(Time);
        AccessTokens = new FakeAccessTokenIssuer(Time);
        SessionTokens = new SessionTokenFactory(AccessTokens, Secrets, RefreshTokens);
    }

    /// <summary>The clock.</summary>
    public FixedTimeProvider Time { get; } = new();

    /// <summary>The users.</summary>
    public FakeUserRepository Users { get; } = new();

    /// <summary>Profile, account and people queries over <see cref="Users"/>.</summary>
    public FakeAccountQueries AccountQueries { get; }

    /// <summary>The apps and their roles.</summary>
    public FakeAppRepository Apps { get; } = new();

    /// <summary>App queries over <see cref="Apps"/>.</summary>
    public FakeAppQueries AppQueries { get; }

    /// <summary>The protection of the last hub admin, over <see cref="Apps"/> and <see cref="Users"/>.</summary>
    public HubAdminGuard HubAdmins { get; }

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
    /// <param name="conferenceRole">Their role in Conference, or <see langword="null"/> for none.</param>
    /// <returns>The user.</returns>
    public User AddUser(string username = "ana", string password = "correct-password", string? conferenceRole = "Host")
    {
        User user = User.Create("Ana", "Reyes", $"{username}@example.com", username, Hasher.Hash(password)).Value;
        if (conferenceRole is not null)
        {
            GiveRole(user, "conference", conferenceRole);
        }

        Users.Add(user);
        return user;
    }

    /// <summary>Adds a hub admin and makes them the one who is signed in.</summary>
    /// <param name="username">The username.</param>
    /// <returns>The hub admin.</returns>
    public User SignInHubAdmin(string username = "boss")
    {
        User hubAdmin = AddHubAdmin(username);
        CurrentUser.SignIn(hubAdmin.Id, Guid.NewGuid());
        return hubAdmin;
    }

    /// <summary>Adds a user whose only role is hub admin.</summary>
    /// <param name="username">The username.</param>
    /// <returns>The hub admin.</returns>
    public User AddHubAdmin(string username)
    {
        User hubAdmin = AddUser(username, conferenceRole: null);
        GiveRole(hubAdmin, App.HubCode, AppRole.HubAdmin);
        return hubAdmin;
    }

    /// <summary>Gives a user one of the roles in <see cref="Apps"/>.</summary>
    /// <param name="user">The user.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role; it must exist in that app.</param>
    public void GiveRole(User user, string appCode, string roleName)
    {
        AppRole role = Apps.Apps.Single(app => app.Code == appCode).Roles.Single(role => role.Name == roleName);
        user.GiveRole(role);
    }
}
