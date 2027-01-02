using Conference.Application.Abstractions;
using Conference.Infrastructure;
using Conference.Infrastructure.Identity;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Conference.IntegrationTests.Infrastructure;

/// <summary>Checks how AddInfrastructure wires the database context, presentation storage and the call to identity. Never connects.</summary>
public class DependencyInjectionTests
{
    private const string Placeholder = "Host=localhost;Database=x;Username=x;Password=x;SSL Mode=Require";

    private static ServiceProvider BuildProvider(string environment = "Development", Dictionary<string, string?>? extra = null)
    {
        Dictionary<string, string?> settings = new()
        {
            ["ConnectionStrings:Default"] = Placeholder,
            ["Identity:BaseUrl"] = "https://identity.example.test",
        };
        foreach (KeyValuePair<string, string?> setting in extra ?? [])
        {
            settings[setting.Key] = setting.Value;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        ServiceCollection services = new();
        services.AddInfrastructure(configuration, new TestHostEnvironment(environment));
        services.AddSingleton<ICurrentUser>(new TestCurrentUser(Guid.NewGuid()));
        services.AddSingleton<ICallerAccessToken>(new NoCallerToken());
        // The API registers these; the presentation store needs them.
        services.AddSingleton(new PresentationOptions());
        services.AddLogging();

        // ValidateScopes catches a scoped dependency (AuditInterceptor) being resolved from the root.
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Test]
    public void DbContext_UsesRetryingExecutionStrategy()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();

        Assert.That(context.Database.CreateExecutionStrategy().RetriesOnFailure, Is.True);
    }

    [Test]
    public void DbContext_UsesConfiguredDefaultConnectionString()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();

        Assert.That(context.Database.GetConnectionString(), Is.EqualTo(Placeholder));
    }

    [Test]
    public void Storage_InDevelopmentWithoutSettings_IsInMemory()
    {
        using ServiceProvider provider = BuildProvider();

        Assert.That(provider.GetRequiredService<IObjectStorage>(), Is.InstanceOf<InMemoryObjectStorage>());
    }

    [Test]
    public void Storage_WithSettings_IsR2_AndTheStoreIsOneInstance()
    {
        using ServiceProvider provider = BuildProvider("Production", new()
        {
            ["PresentationStorage:AccountId"] = "account",
            ["PresentationStorage:Bucket"] = "bucket",
            ["PresentationStorage:AccessKeyId"] = "key-id",
            ["PresentationStorage:SecretAccessKey"] = "secret",
        });

        Assert.Multiple(() =>
        {
            // Building the client doesn't connect, so this needs no network.
            Assert.That(provider.GetRequiredService<IObjectStorage>(), Is.InstanceOf<R2ObjectStorage>());
            Assert.That(provider.GetRequiredService<IPresentationStore>(), Is.SameAs(provider.GetRequiredService<PresentationStore>()), "the loader fills the one the handlers use");
        });
    }

    [Test]
    public void StorageSettings_OutsideDevelopment_AreRequired_AndTheMessageNamesOnlyTheMissingKeys()
    {
        using ServiceProvider provider = BuildProvider("Production", new()
        {
            ["PresentationStorage:Bucket"] = "arbc-askus-presentations",
            ["PresentationStorage:AccessKeyId"] = "key-id-value",
        });

        OptionsValidationException? refused = Assert.Throws<OptionsValidationException>(
            () => _ = provider.GetRequiredService<IOptions<PresentationStorageOptions>>().Value);

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("PresentationStorage:AccountId"));
            Assert.That(refused?.Message, Does.Contain("PresentationStorage:SecretAccessKey"));
            Assert.That(refused?.Message, Does.Not.Contain("PresentationStorage:Bucket"));
            Assert.That(refused?.Message, Does.Not.Contain("PresentationStorage:AccessKeyId"));
            Assert.That(refused?.Message, Does.Not.Contain("key-id-value"), "never a value");
        });
    }

    [Test]
    public void SpeakerDirectory_AsksIdentity_AndWaits20SecondsAtMost()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(IdentitySpeakerDirectory.ClientName);

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<ISpeakerDirectory>(), Is.InstanceOf<IdentitySpeakerDirectory>());
            Assert.That(client.BaseAddress, Is.EqualTo(new Uri("https://identity.example.test")));
            Assert.That(client.Timeout, Is.EqualTo(TimeSpan.FromSeconds(20)));
        });
    }

    private sealed class NoCallerToken : ICallerAccessToken
    {
        public string? Value => null;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "Conference.IntegrationTests.Infrastructure";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
