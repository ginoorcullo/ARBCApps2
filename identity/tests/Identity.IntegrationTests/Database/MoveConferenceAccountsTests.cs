using DotNet.Testcontainers.Containers;
using Identity.Application.Abstractions;
using Identity.Application.Auth;
using Identity.Application.Auth.Login;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Security;
using Identity.IntegrationTests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// The owner's two SQL files in <c>identity/tools</c>, run with <c>psql</c> the way the owner's script runs them: every
/// Conference account arrives in identity as it was, or nothing changes at all.
/// </summary>
/// <remarks>
/// The files save their own work, so nothing can be rolled back. These tests have two databases of their own in the same
/// container: one with Conference's tables and one with identity's.
/// </remarks>
public class MoveConferenceAccountsTests
{
    private const string ConferenceDatabase = "move_accounts_conference";
    private const string IdentityDatabase = "move_accounts_identity";
    private const string Password = "correct horse battery";

    // psql's exit code when a statement in a file failed.
    private const long ScriptFailed = 3;

    private static readonly string PasswordHash = new AspNetPasswordHasher().Hash(Password);

    // All eight values differ, so a test sees when two columns are mixed up. With microseconds, the most PostgreSQL stores.
    private static readonly Audit AccountAudit = new(
        new Guid("0197a0b0-0000-7000-8000-0000000000a1"),
        new DateTime(2026, 11, 6, 8, 15, 30, 123, 456, DateTimeKind.Utc),
        new Guid("0197a0b0-0000-7000-8000-0000000000a2"),
        new DateTime(2026, 11, 7, 9, 30, 45, 234, 567, DateTimeKind.Utc));

    private static readonly Audit PasswordAudit = new(
        new Guid("0197a0b0-0000-7000-8000-0000000000b1"),
        new DateTime(2026, 11, 8, 10, 45, 10, 345, 678, DateTimeKind.Utc),
        new Guid("0197a0b0-0000-7000-8000-0000000000b2"),
        new DateTime(2026, 11, 9, 11, 50, 20, 456, 789, DateTimeKind.Utc));

    private static readonly ConferenceAccount Ana = new(NewId(1), "Ana", "Reyes", "ana@example.com", "ana", AccessId: 1);
    private static readonly ConferenceAccount Ben = new(NewId(2), "Ben", "de la Cruz", "Ben@Example.com", "BenC", AccessId: 2);
    private static readonly ConferenceAccount Gia = new(NewId(3), "Gia", "Santos", "gia@example.com", "gia", AccessId: 3);
    private static readonly ConferenceAccount Carlo = new(NewId(4), "Carlo", "Lim", "carlo@example.com", "carlo", AccessId: 4);

    // A tab and a backslash separate and escape values on the way from one psql to the other.
    private static readonly ConferenceAccount Nina = new(NewId(5), "Niña", "Peña\tO'Neil \\ Jr.", "nina@example.com", "niña", AccessId: 5);

    /// <summary>One account per access level: Admin, Host, Guest, Co-Host and Speaker.</summary>
    private static readonly ConferenceAccount[] OnePerLevel = [Ana, Ben, Gia, Carlo, Nina];

    private string _conference = string.Empty; // Both are set in CreateDatabasesAsync before any test runs.
    private string _identity = string.Empty;

    private sealed record Audit(Guid CreatedBy, DateTime CreatedDate, Guid UpdatedBy, DateTime UpdatedDate)
    {
        public static Audit Of(AuditableEntity entity) =>
            new(entity.CreatedBy, entity.CreatedDate, entity.UpdatedBy, entity.UpdatedDate);
    }

    private sealed record ConferenceAccount(
        Guid Id, string FirstName, string LastName, string Email, string Username, int AccessId);

    private sealed record MoveResult(long? ExitCode, string Output, string Error);

    private static Guid NewId(int number) => new($"0197a0b0-0000-7000-8000-{number:D12}");

    [OneTimeSetUp]
    public async Task CreateDatabasesAsync()
    {
        _conference = await PostgresFixture.CreateDatabaseAsync(ConferenceDatabase);
        await ExecuteAsync(_conference, await File.ReadAllTextAsync(FileInOutput("Database", "conference-tables.sql"), CancellationToken.None));

        _identity = await PostgresFixture.CreateDatabaseAsync(IdentityDatabase);
        await using IdentityDbContext context = NewContext();
        await context.Database.MigrateAsync(CancellationToken.None);

        foreach (string file in new[] { "export-conference-accounts.sql", "move-conference-accounts.sql" })
        {
            byte[] content = await File.ReadAllBytesAsync(FileInOutput("tools", file), CancellationToken.None);
            await PostgresFixture.Container.CopyAsync(content, $"/tools/{file}", ct: CancellationToken.None);
        }
    }

    [SetUp]
    public async Task StartWithOneAccountPerLevelAsync()
    {
        await ExecuteAsync(_conference, "DELETE FROM users.\"User\"");
        await ExecuteAsync(_identity, "DELETE FROM identity.\"User\"");
        foreach (ConferenceAccount account in OnePerLevel)
        {
            await AddToConferenceAsync(account);
        }
    }

    private static string FileInOutput(string folder, string file) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, folder, file);

    private IdentityDbContext NewContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(_identity).Options);

    private static async Task ExecuteAsync(string connectionString, string sql, params object[] values)
    {
        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using NpgsqlCommand command = new(sql, connection);
        foreach (object value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task AddToConferenceAsync(ConferenceAccount account)
    {
        await ExecuteAsync(
            _conference,
            """
            INSERT INTO users."User" (
                "Id", "FirstName", "LastName", "Email", "Username", "AccessId",
                "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)
            """,
            account.Id,
            account.FirstName,
            account.LastName,
            account.Email,
            account.Username,
            account.AccessId,
            AccountAudit.CreatedBy,
            AccountAudit.CreatedDate,
            AccountAudit.UpdatedBy,
            AccountAudit.UpdatedDate);
        await ExecuteAsync(
            _conference,
            """
            INSERT INTO users."UserDetails" ("UserId", "Password", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            VALUES ($1, $2, $3, $4, $5, $6)
            """,
            account.Id,
            PasswordHash,
            PasswordAudit.CreatedBy,
            PasswordAudit.CreatedDate,
            PasswordAudit.UpdatedBy,
            PasswordAudit.UpdatedDate);
    }

    /// <summary>Stores an account that was made in identity, so Conference doesn't have it.</summary>
    private async Task<Guid> AddToIdentityAsync(string email, string username)
    {
        await using IdentityDbContext context = NewContext();
        User user = User.Create("Someone", "Else", email, username, "hash").Value;
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    private async Task<List<User>> ReadIdentityAsync()
    {
        await using IdentityDbContext context = NewContext();
        return await context.Users
            .Include(user => user.Details)
            .Include(user => user.Roles)
            .AsNoTracking()
            .OrderBy(user => user.Id)
            .ToListAsync(CancellationToken.None);
    }

    /// <summary>Runs both files, connected by a pipe, and checks that neither shows anything about a person.</summary>
    /// <param name="expected">The number of accounts that the owner's script counted before.</param>
    /// <param name="between">A command between the two, which can lose a part of the accounts.</param>
    private static async Task<MoveResult> MoveAsync(int expected, string between = "cat")
    {
        string command =
            $"psql -U postgres -d {ConferenceDatabase} -X -f /tools/export-conference-accounts.sql"
            + $" | {between}"
            + $" | psql -U postgres -d {IdentityDatabase} -X -v expected={expected} -f /tools/move-conference-accounts.sql";
        ExecResult result = await PostgresFixture.Container.ExecAsync(["sh", "-c", command], CancellationToken.None);

        string everythingShown = result.Stdout + result.Stderr;
        Assert.Multiple(() =>
        {
            // The first characters of every hash, so a part of one is found too.
            Assert.That(everythingShown, Does.Not.Contain(PasswordHash[..6]), "A password hash was shown.");
            Assert.That(everythingShown, Does.Not.Contain("@"), "An email was shown.");
        });
        return new MoveResult(result.ExitCode, result.Stdout.Trim(), result.Stderr);
    }

    private static async Task MoveSucceedsAsync(int expected, string counts)
    {
        MoveResult result = await MoveAsync(expected);
        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.Zero);
            Assert.That(result.Output, Is.EqualTo(counts));
            Assert.That(result.Error, Is.Empty);
        });
    }

    /// <summary>Runs a move that must be refused, and returns the reason it gave.</summary>
    private static async Task<string> MoveIsRefusedAsync(int expected, string between = "cat")
    {
        MoveResult result = await MoveAsync(expected, between);
        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.EqualTo(ScriptFailed), result.Error);
            Assert.That(result.Output, Is.Empty, "It must not report counts for a move that didn't happen.");
        });
        return result.Error;
    }

    [Test]
    public async Task FirstRun_AddsEveryAccount_WithItsAccessLevelAsConferenceRole()
    {
        await MoveSucceedsAsync(expected: 5, "read=5 added=5 skipped=0");

        List<User> users = await ReadIdentityAsync();
        IEnumerable<string> roles = users.Select(user =>
            $"{user.FirstName}: {string.Join(", ", user.Roles.Select(role => $"{role.AppCode} {role.RoleName}"))}");
        Assert.Multiple(() =>
        {
            Assert.That(roles, Is.EqualTo(new[]
            {
                "Ana: conference Admin",
                "Ben: conference Host",
                "Gia: ",
                "Carlo: conference CoHost",
                "Niña: conference Speaker",
            }));
            Assert.That(users.Where(user => user.IsHubAdmin), Is.Empty);
        });
    }

    [Test]
    public async Task MovedAccounts_KeepTheirIdNamesSignInDetailsAndAuditValues()
    {
        await MoveAsync(expected: 5);

        List<User> users = await ReadIdentityAsync();
        Assert.That(
            users.Select(user => (user.Id, user.FirstName, user.LastName, user.Email, user.Username)),
            Is.EqualTo(OnePerLevel.Select(a => (a.Id, a.FirstName, a.LastName, a.Email, a.Username))));
        Assert.Multiple(() =>
        {
            Assert.That(users.Select(user => user.Details.Password), Is.All.EqualTo(PasswordHash));
            Assert.That(users.Select(Audit.Of), Is.All.EqualTo(AccountAudit));
            Assert.That(users.Select(user => Audit.Of(user.Details)), Is.All.EqualTo(PasswordAudit));
            Assert.That(users.SelectMany(user => user.Roles).Select(Audit.Of), Is.All.EqualTo(AccountAudit));
        });
    }

    [Test]
    public async Task MovedAccounts_StartTurnedOnAndUnlocked_WithoutSessionsOrCodes()
    {
        await ExecuteAsync(
            _conference, "UPDATE users.\"User\" SET \"FailedSignInCount\" = 3, \"LockoutEndsAt\" = now() + interval '1 hour'");
        await ExecuteAsync(
            _conference,
            """
            INSERT INTO users."RefreshToken" (
                "Id", "UserId", "SessionId", "TokenHash", "ExpiresAt", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            VALUES (gen_random_uuid(), $1, gen_random_uuid(), 'hash', now() + interval '1 day', $1, now(), $1, now())
            """,
            Ana.Id);
        await ExecuteAsync(
            _conference,
            """
            INSERT INTO users."PasswordResetCode" (
                "Id", "UserId", "CodeHash", "ExpiresAt", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            VALUES (gen_random_uuid(), $1, 'hash', now() + interval '1 day', $1, now(), $1, now())
            """,
            Ana.Id);

        await MoveAsync(expected: 5);

        List<User> users = await ReadIdentityAsync();
        await using IdentityDbContext context = NewContext();
        int sessions = await context.RefreshTokens.CountAsync(CancellationToken.None);
        int codes = await context.PasswordResetCodes.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(users, Has.Count.EqualTo(5));
            Assert.That(users.Select(user => user.IsActive), Is.All.True);
            Assert.That(users.Select(user => user.FailedSignInCount), Is.All.Zero);
            Assert.That(users.Select(user => user.LockoutEndsAt), Is.All.Null);
            Assert.That(sessions, Is.Zero);
            Assert.That(codes, Is.Zero);
        });
    }

    [TestCase("ana")]
    [TestCase("ana@example.com")]
    public async Task MovedAccount_SignsInWithItsOldPassword(string login)
    {
        await MoveAsync(expected: 5);

        Result<AuthTokens> wrongPassword = await SignInAsync(login, "not the password");
        Result<AuthTokens> oldPassword = await SignInAsync(login, Password);

        Assert.That(oldPassword.IsSuccess, Is.True);
        JsonWebToken token = new(oldPassword.Value.AccessToken);
        Assert.Multiple(() =>
        {
            Assert.That(wrongPassword.IsFailure, Is.True);
            Assert.That(token.Subject, Is.EqualTo(Ana.Id.ToString()));
            Assert.That(token.GetClaim(HubClaims.RoleFor("conference")).Value, Is.EqualTo("Admin"));
        });
    }

    private async Task<Result<AuthTokens>> SignInAsync(string login, string password)
    {
        AuthOptions options = new() { SigningKey = TestSigningKeys.Private, Issuer = ApiFactory.TestIssuer };
        await using IdentityDbContext context = NewContext();
        RefreshTokenRepository refreshTokens = new(context, NullLogger<RefreshTokenRepository>.Instance);
        LoginCommandHandler handler = new(
            new UserRepository(context),
            new AspNetPasswordHasher(),
            new SessionTokenFactory(new RsaAccessTokenIssuer(options, TimeProvider.System), new Sha256SecretGenerator(), refreshTokens),
            refreshTokens,
            new UnitOfWork(context),
            options,
            TimeProvider.System,
            new LoggerSecurityEventLog(NullLogger<LoggerSecurityEventLog>.Instance));
        return await handler.Handle(new LoginCommand(login, password), CancellationToken.None);
    }

    [Test]
    public async Task SecondRun_AddsNothing()
    {
        await MoveAsync(expected: 5);

        await MoveSucceedsAsync(expected: 5, "read=5 added=0 skipped=5");

        Assert.That(await ReadIdentityAsync(), Has.Count.EqualTo(5));
    }

    [Test]
    public async Task LaterRun_AddsOnlyTheMissingAccount()
    {
        await MoveAsync(expected: 5);
        ConferenceAccount dan = new(NewId(6), "Dan", "Tan", "dan@example.com", "dan", AccessId: 2);
        await AddToConferenceAsync(dan);

        await MoveSucceedsAsync(expected: 6, "read=6 added=1 skipped=5");

        List<User> users = await ReadIdentityAsync();
        Assert.That(users.Single(user => user.Id == dan.Id).RoleIn("conference"), Is.EqualTo("Host"));
    }

    [Test]
    public async Task AccountThatChangedOnBothSides_IsSkipped_AndKeepsWhatIdentityHas()
    {
        await MoveAsync(expected: 5);
        await using (IdentityDbContext context = NewContext())
        {
            User ana = await context.Users
                .Include(user => user.Details)
                .Include(user => user.Roles)
                .SingleAsync(user => user.Id == Ana.Id, CancellationToken.None);
            await TestRoles.GiveAsync(context, ana, "conference", "Speaker");
            await TestRoles.GiveAsync(context, ana, App.HubCode, AppRole.HubAdmin);
            ana.ChangePasswordHash("new hash");
            ana.TurnOff();
            await context.SaveChangesAsync(CancellationToken.None);
        }

        // An access level that would stop a new account doesn't matter for one that is skipped.
        await ExecuteAsync(
            _conference, "UPDATE users.\"User\" SET \"LastName\" = 'Changed', \"AccessId\" = 99 WHERE \"Id\" = $1", Ana.Id);

        await MoveSucceedsAsync(expected: 5, "read=5 added=0 skipped=5");

        User kept = (await ReadIdentityAsync()).Single(user => user.Id == Ana.Id);
        Assert.Multiple(() =>
        {
            Assert.That(kept.LastName, Is.EqualTo("Reyes"));
            Assert.That(kept.RoleIn("conference"), Is.EqualTo("Speaker"));
            Assert.That(kept.IsHubAdmin, Is.True);
            Assert.That(kept.Details.Password, Is.EqualTo("new hash"));
            Assert.That(kept.IsActive, Is.False);
        });
    }

    [TestCase("ANA@example.com", "someone", "email")]
    [TestCase("someone@example.com", "ANA", "username")]
    public async Task EmailOrUsernameOfAnotherAccount_InAnyLetterCase_CancelsEverything(string email, string username, string taken)
    {
        Guid someoneElse = await AddToIdentityAsync(email, username);

        string reason = await MoveIsRefusedAsync(expected: 5);

        List<User> users = await ReadIdentityAsync();
        Assert.Multiple(() =>
        {
            Assert.That(reason, Does.Contain("Nothing was moved."));
            Assert.That(reason, Does.Contain($"Account {Ana.Id}: its {taken} is already used in identity by account {someoneElse}."));
            Assert.That(users.Select(user => user.Id), Is.EqualTo(new[] { someoneElse }));
        });
    }

    [Test]
    public async Task UsernameOfASkippedAccount_MayBelongToSomeoneElseByNow()
    {
        await MoveAsync(expected: 5);
        await ExecuteAsync(
            _identity, "UPDATE identity.\"User\" SET \"Username\" = 'ana2', \"Email\" = 'ana2@example.com' WHERE \"Id\" = $1", Ana.Id);
        await AddToIdentityAsync(Ana.Email, Ana.Username);

        await MoveSucceedsAsync(expected: 5, "read=5 added=0 skipped=5");
    }

    [Test]
    public async Task UnknownAccessLevel_CancelsEverything()
    {
        await ExecuteAsync(_conference, "UPDATE users.\"User\" SET \"AccessId\" = 6 WHERE \"Id\" = $1", Nina.Id);

        string reason = await MoveIsRefusedAsync(expected: 5);

        List<User> users = await ReadIdentityAsync();
        Assert.Multiple(() =>
        {
            Assert.That(reason, Does.Contain($"Account {Nina.Id}: its access level 6 is unknown."));
            Assert.That(users, Is.Empty);
        });
    }

    [Test]
    public async Task AccountWithoutAPassword_CancelsEverything()
    {
        await ExecuteAsync(_conference, "DELETE FROM users.\"UserDetails\" WHERE \"UserId\" = $1", Gia.Id);

        string reason = await MoveIsRefusedAsync(expected: 5);

        List<User> users = await ReadIdentityAsync();
        Assert.Multiple(() =>
        {
            Assert.That(reason, Does.Contain($"Account {Gia.Id}: it has no password in Conference."));
            Assert.That(users, Is.Empty);
        });
    }

    [Test]
    public async Task SeveralProblems_AreAllReported()
    {
        await AddToIdentityAsync(Ana.Email, "someone");
        await ExecuteAsync(_conference, "UPDATE users.\"User\" SET \"AccessId\" = 6 WHERE \"Id\" = $1", Nina.Id);

        string reason = await MoveIsRefusedAsync(expected: 7);

        Assert.Multiple(() =>
        {
            Assert.That(reason, Does.Contain("5 accounts arrived, but Conference has 7."));
            Assert.That(reason, Does.Contain($"Account {Ana.Id}: its email"));
            Assert.That(reason, Does.Contain($"Account {Nina.Id}: its access level"));
        });
    }

    [TestCase(4)]
    [TestCase(6)]
    public async Task OtherNumberThanWasCounted_CancelsEverything(int counted)
    {
        string reason = await MoveIsRefusedAsync(counted);

        List<User> users = await ReadIdentityAsync();
        Assert.Multiple(() =>
        {
            Assert.That(reason, Does.Contain($"5 accounts arrived, but Conference has {counted}."));
            Assert.That(users, Is.Empty);
        });
    }

    [Test]
    public async Task FailureWhileAddingTheLastRows_CancelsEverything()
    {
        // Roles are added last, so by then the accounts and passwords are already in their tables.
        await ExecuteAsync(
            _identity, "ALTER TABLE identity.\"UserAppRole\" ADD CONSTRAINT refuse_speakers CHECK (\"RoleName\" <> 'Speaker')");
        try
        {
            string reason = await MoveIsRefusedAsync(expected: 5);

            Assert.That(reason, Does.Contain("refuse_speakers"));
            Assert.That(await ReadIdentityAsync(), Is.Empty);
        }
        finally
        {
            await ExecuteAsync(_identity, "ALTER TABLE identity.\"UserAppRole\" DROP CONSTRAINT refuse_speakers");
        }
    }

    [TestCase("head -n 4", TestName = "ConnectionThatBreaks_CancelsEverything(after a whole account)")]
    [TestCase("head -c -2", TestName = "ConnectionThatBreaks_CancelsEverything(in the last ID)")]
    [TestCase("head -c -45", TestName = "ConnectionThatBreaks_CancelsEverything(in the last date)")]
    [TestCase("head -c -200", TestName = "ConnectionThatBreaks_CancelsEverything(in the last password)")]
    [TestCase("head -c 0", TestName = "ConnectionThatBreaks_CancelsEverything(before the first account)")]
    public async Task ConnectionThatBreaks_CancelsEverything(string cut)
    {
        await MoveIsRefusedAsync(expected: 5, between: cut);

        Assert.That(await ReadIdentityAsync(), Is.Empty);
    }
}
