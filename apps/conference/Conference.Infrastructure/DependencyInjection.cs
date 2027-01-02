using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Infrastructure.Identity;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Application;
using Shared.Infrastructure;

namespace Conference.Infrastructure;

/// <summary>
/// Registers the Infrastructure layer's services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the database context (PostgreSQL, retry on transient failures, audit interceptor) and checks the
    /// connection setting when the app starts. Never applies migrations (FR-026). Also adds where presentations are
    /// kept (feature 018) and how to ask identity who the Speakers are, and checks those settings when the app starts.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">
    /// The app configuration; <c>ConnectionStrings:Default</c>, <c>PresentationStorage</c> and <c>Identity</c> are read
    /// from it.
    /// </param>
    /// <param name="environment">The hosting environment: outside Development, presentation storage and https for identity are
    /// required.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddDatabaseOptions(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<ISecretGenerator, Sha256SecretGenerator>();
        services.AddSingleton<ISecurityEventLog, LoggerSecurityEventLog>();
        // The audit step only needs the user's ID, so it gets the same object under a smaller interface.
        services.AddScoped<IAuditUser>(serviceProvider => serviceProvider.GetRequiredService<ICurrentUser>());
        services.AddScoped<AuditInterceptor>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetCodeRepository, PasswordResetCodeRepository>();
        services.AddScoped<IUserQueries, UserQueries>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<IQuestionQueries, QuestionQueries>();
        services.AddScoped<IQueueStateRepository, QueueStateRepository>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        // One instance per process: it holds the index of presentations and the screen state, and the bucket holds the
        // rest (feature 018, research R3). One API instance only. It takes PresentationOptions directly, which the API
        // registers, as it does QueueOptions. The loader fills it in the background when the host starts (research R6).
        // The writer saves the screen and last-used times behind the requests (research R5). Registered as a hosted
        // service before the loader, so it stops after it and writes what's pending on the way out.
        services.AddSingleton<PresentationStateWriter>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<PresentationStateWriter>());
        services.AddSingleton<PresentationStore>();
        services.AddSingleton<IPresentationStore>(serviceProvider => serviceProvider.GetRequiredService<PresentationStore>());
        services.AddHostedService<PresentationLibraryLoader>();

        // Where presentations are kept (feature 018, research R8). Checked when the host starts, like the database.
        services.AddOptions<PresentationStorageOptions>()
            .Bind(configuration.GetSection(PresentationStorageOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PresentationStorageOptions>>(new PresentationStorageOptionsValidator(environment));
        services.AddSingleton<IObjectStorage>(CreateObjectStorage);

        // Who the Speakers are. The client has its own time limit, so a page never hangs while identity wakes up.
        services.AddOptions<IdentityOptions>()
            .Bind(configuration.GetSection(IdentityOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<IdentityOptions>>(new IdentityOptionsValidator(environment));
        services.AddHttpClient<ISpeakerDirectory, IdentitySpeakerDirectory>(
            IdentitySpeakerDirectory.ClientName,
            (serviceProvider, client) =>
            {
                client.BaseAddress = new Uri(serviceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value.BaseUrl);
                client.Timeout = IdentitySpeakerDirectory.MaxWait;
            });

        services.AddDbContext<ConferenceDbContext>((serviceProvider, options) => options
            .UseNpgsql(
                serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString,
                npgsql => npgsql.EnableNeonRetry())
            .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>()));

        return services;
    }

    /// <summary>
    /// R2 when <c>PresentationStorage</c> is set; otherwise memory, which the startup check allows only in Development.
    /// </summary>
    private static IObjectStorage CreateObjectStorage(IServiceProvider serviceProvider)
    {
        PresentationStorageOptions options = serviceProvider.GetRequiredService<IOptions<PresentationStorageOptions>>().Value;
        TimeProvider timeProvider = serviceProvider.GetRequiredService<TimeProvider>();
        if (!options.IsConfigured)
        {
            serviceProvider.GetService<ILoggerFactory>()
                ?.CreateLogger(typeof(InMemoryObjectStorage))
                .LogWarning("Presentations are kept in memory only; set PresentationStorage:* to use R2.");
            return new InMemoryObjectStorage(timeProvider);
        }

        // Disposed with the container, which owns singletons it created.
        return new R2ObjectStorage(options);
    }
}
