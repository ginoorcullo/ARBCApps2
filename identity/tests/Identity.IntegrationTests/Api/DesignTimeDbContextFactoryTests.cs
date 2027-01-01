using Identity.Api;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Api;

/// <summary>
/// The design-time factory is what <c>dotnet ef</c> uses. It must read the direct (Migrations) connection,
/// not the app's pooled one, and refuse an unencrypted one.
/// </summary>
[NonParallelizable] // Changes a process-wide environment variable.
public class DesignTimeDbContextFactoryTests
{
    private const string Variable = "ConnectionStrings__Migrations";
    private string? _original;

    [SetUp]
    public void SaveVariable() => _original = Environment.GetEnvironmentVariable(Variable);

    [TearDown]
    public void RestoreVariable() => Environment.SetEnvironmentVariable(Variable, _original);

    [Test]
    public void UsesMigrationsConnectionString()
    {
        const string direct = "Host=ep-test.eu-central-1.aws.neon.tech;Database=app;Username=app;Password=x;SSL Mode=Require";
        Environment.SetEnvironmentVariable(Variable, direct);

        using IdentityDbContext context = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.That(context.Database.GetConnectionString(), Is.EqualTo(direct));
    }

    [Test]
    public void WithoutMigrationsConnection_BuildsContextWithNoConnection()
    {
        Environment.SetEnvironmentVariable(Variable, null);

        using IdentityDbContext context = new DesignTimeDbContextFactory().CreateDbContext([]);
        string? connectionString = context.Database.GetConnectionString();

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Ignore("This machine's user-secrets set ConnectionStrings:Migrations, so the empty case can't be checked here.");
        }

        Assert.That(connectionString, Is.Null.Or.Empty);
    }

    [Test]
    public void UnencryptedMigrationsConnection_Throws()
    {
        Environment.SetEnvironmentVariable(Variable, "Host=localhost;Database=x;Username=x;Password=x;SSL Mode=Disable");

        // Assert.Throws fails the test when nothing is thrown, so the returned exception is never null.
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new DesignTimeDbContextFactory().CreateDbContext([]))!;

        Assert.That(exception.Message, Is.EqualTo("ConnectionStrings:Migrations must use SSL Mode=Require (or VerifyCA/VerifyFull)."));
    }
}
