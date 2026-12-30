using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Infrastructure;

namespace Shared.UnitTests.Infrastructure;

/// <summary>The registration reads the right setting and checks it when the host starts. Never connects.</summary>
public class DatabaseOptionsExtensionsTests
{
    private const string Password = "not-a-real-password";

    private static ServiceProvider BuildProvider(string connectionString)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = connectionString })
            .Build();

        return new ServiceCollection().AddDatabaseOptions(configuration).BuildServiceProvider();
    }

    [Test]
    public void GoodSetting_IsReadAndPassesTheStartupCheck()
    {
        const string connectionString = $"Host=localhost;Password={Password};SSL Mode=Require";
        using ServiceProvider provider = BuildProvider(connectionString);

        // The host calls this validator when it starts.
        Assert.DoesNotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
        Assert.That(
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString,
            Is.EqualTo(connectionString));
    }

    [TestCase($"Host=localhost;Password={Password};SSL Mode=Prefer")]
    [TestCase($"Password={Password};this is ==== broken")]
    public void BadSetting_StopsTheStartWithoutShowingThePassword(string connectionString)
    {
        using ServiceProvider provider = BuildProvider(connectionString);

        OptionsValidationException? refused = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("ConnectionStrings:Default"));
            Assert.That(refused?.ToString(), Does.Not.Contain(Password));
        });
    }
}
