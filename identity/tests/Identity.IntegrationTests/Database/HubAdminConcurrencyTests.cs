using Identity.Application.Accounts;
using Identity.Application.Accounts.RemoveRole;
using Identity.Application.Accounts.SetAccountActive;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Security;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Shared.Domain;
using Shared.Infrastructure;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Two hub admins take each other away at the same moment. Each of them alone may do it, because the other one is left. Both
/// together would leave nobody who can manage accounts.
/// </summary>
/// <remarks>
/// Needs two real transactions, so it can't use <see cref="DatabaseTestBase"/>, which runs everything in one and rolls it
/// back. What these tests save stays, so they have their own database in the same container.
/// </remarks>
public class HubAdminConcurrencyTests
{
    private const string DatabaseName = "hub_admin_concurrency";

    private readonly CapturingLogger<LoggerSecurityEventLog> _logger = new();
    private string _connectionString = string.Empty; // Set in CreateDatabaseAsync before any test runs.

    /// <summary>One of the two ways to take away a hub admin.</summary>
    public enum Way
    {
        /// <summary>Take away the role.</summary>
        RemoveRole,

        /// <summary>Turn the account off.</summary>
        TurnOff,
    }

    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        await using (NpgsqlConnection connection = new(PostgresFixture.ConnectionString))
        {
            await connection.OpenAsync(CancellationToken.None);
            await using NpgsqlCommand command = new($"CREATE DATABASE {DatabaseName}", connection);
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }

        _connectionString = new NpgsqlConnectionStringBuilder(PostgresFixture.ConnectionString) { Database = DatabaseName }.ConnectionString;
        await using IdentityDbContext context = NewContext(SystemIdentity.Id);
        await context.Database.MigrateAsync(CancellationToken.None);
    }

    [SetUp]
    public async Task DeleteAccountsAsync()
    {
        _logger.Entries.Clear();
        await using IdentityDbContext context = NewContext(SystemIdentity.Id);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM identity.\"User\"", CancellationToken.None);
    }

    private IdentityDbContext NewContext(Guid userId) =>
        new(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(_connectionString)
            .AddInterceptors(new AuditInterceptor(new TestCurrentUser(userId), TimeProvider.System))
            .Options);

    private async Task<Guid> SaveHubAdminAsync(string username)
    {
        await using IdentityDbContext context = NewContext(SystemIdentity.Id);
        User user = User.Create(username, "Tester", $"{username}@example.com", username, "hash").Value;
        await TestRoles.GiveAsync(context, user, App.HubCode, AppRole.HubAdmin);
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    private async Task<Result<AccountDto>> TakeAwayAsync(Way way, Guid target, Guid by, Barrier bothHaveRead)
    {
        await using IdentityDbContext context = NewContext(by);
        TestCurrentUser currentUser = new(by);
        UserRepository users = new(context);
        HubAdminGuard guard = new(new AppRepository(context), users);
        WaitingUnitOfWork unitOfWork = new(new UnitOfWork(context), bothHaveRead);
        LoggerSecurityEventLog securityLog = new(_logger);

        return way switch
        {
            Way.RemoveRole => await new RemoveRoleCommandHandler(users, guard, unitOfWork, currentUser, securityLog)
                .Handle(new RemoveRoleCommand(target, App.HubCode), CancellationToken.None),
            Way.TurnOff => await new SetAccountActiveCommandHandler(
                    users,
                    guard,
                    new RefreshTokenRepository(context, NullLogger<RefreshTokenRepository>.Instance),
                    new PasswordResetCodeRepository(context),
                    unitOfWork,
                    currentUser,
                    TimeProvider.System,
                    securityLog)
                .Handle(new SetAccountActiveCommand(target, IsActive: false), CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(way)),
        };
    }

    [TestCase(Way.RemoveRole, Way.RemoveRole)]
    [TestCase(Way.TurnOff, Way.TurnOff)]
    [TestCase(Way.RemoveRole, Way.TurnOff)]
    public async Task TwoHubAdmins_WhoTakeEachOtherAwayAtTheSameMoment_LeaveExactlyOne(Way firstWay, Way secondWay)
    {
        Guid ana = await SaveHubAdminAsync("ana");
        Guid ben = await SaveHubAdminAsync("ben");
        using Barrier bothHaveRead = new(participantCount: 2);

        Result<AccountDto>[] results = await Task.WhenAll(
            TakeAwayAsync(firstWay, target: ben, by: ana, bothHaveRead),
            TakeAwayAsync(secondWay, target: ana, by: ben, bothHaveRead));

        await using IdentityDbContext context = NewContext(SystemIdentity.Id);
        int left = await new UserRepository(context).CountOtherActiveHubAdminsAsync(Guid.Empty, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(left, Is.EqualTo(1));
            Assert.That(results.Count(result => result.IsSuccess), Is.EqualTo(1));
            Assert.That(
                results.Where(result => result.IsFailure).Select(result => result.Error),
                Is.EqualTo(new[] { AccountErrors.ChangedByOthers }));
            Assert.That(_logger.Entries, Has.Count.EqualTo(1), "Only what really happened is in the security log.");
        });
    }
}
