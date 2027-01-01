using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shared.Application;
using Shared.Infrastructure;

namespace Identity.Infrastructure;

/// <summary>
/// Registers the Infrastructure layer's services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the database context (PostgreSQL, retry on transient failures, audit interceptor) and checks the connection
    /// setting when the app starts. Never applies migrations. Also adds the password hasher, the token issuer and the
    /// security log. The API registers <see cref="AuthOptions"/>, which the token issuer needs, and the
    /// <see cref="IPasswordResetSender"/>, which depends on the environment.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The app configuration; <c>ConnectionStrings:Default</c> is read from it.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDatabaseOptions(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<ISecretGenerator, Sha256SecretGenerator>();
        services.AddSingleton<ISecurityEventLog, LoggerSecurityEventLog>();
        services.AddSingleton<IAccessTokenIssuer, RsaAccessTokenIssuer>();
        // The audit step only needs the user's ID, so it gets the same object under a smaller interface.
        services.AddScoped<IAuditUser>(serviceProvider => serviceProvider.GetRequiredService<ICurrentUser>());
        services.AddScoped<AuditInterceptor>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetCodeRepository, PasswordResetCodeRepository>();
        services.AddScoped<IAppRepository, AppRepository>();
        services.AddScoped<IAccountQueries, AccountQueries>();
        services.AddScoped<IAppQueries, AppQueries>();

        services.AddDbContext<IdentityDbContext>((serviceProvider, options) => options
            .UseNpgsql(
                serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString,
                npgsql => npgsql.EnableNeonRetry())
            .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>()));

        return services;
    }
}
