using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>The registration reads the right setting and checks it when the host starts.</summary>
public class UiCorsOptionsExtensionsTests
{
    private static ServiceProvider BuildProvider(params string[] origins)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(origins.Select((origin, index) =>
                new KeyValuePair<string, string?>($"Cors:AllowedOrigins:{index}", origin)))
            .Build();

        return new ServiceCollection()
            .AddSingleton<IHostEnvironment>(new TestHostEnvironment("Production"))
            .AddUiCorsOptions(configuration)
            .BuildServiceProvider();
    }

    [Test]
    public void GoodSetting_IsReadAndPassesTheStartupCheck()
    {
        string[] origins = ["https://app.example.com", "https://preview.example.com"];
        using ServiceProvider provider = BuildProvider(origins);

        // The host calls this validator when it starts.
        Assert.DoesNotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
        Assert.That(provider.GetRequiredService<IOptions<UiCorsOptions>>().Value.AllowedOrigins, Is.EqualTo(origins));
    }

    [Test]
    public void BadSetting_StopsTheStart()
    {
        using ServiceProvider provider = BuildProvider("*");

        OptionsValidationException? refused = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.That(refused?.Message, Does.Contain("Cors:AllowedOrigins").And.Contain("'*'"));
    }
}
