using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Shared.Infrastructure;

/// <summary>Registers <see cref="DatabaseOptions"/> together with its startup check.</summary>
public static class DatabaseOptionsExtensions
{
    /// <summary>
    /// Reads <c>ConnectionStrings:Default</c> into <see cref="DatabaseOptions"/> and stops the app from starting when the
    /// setting is missing, can't be read or doesn't require encryption.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddDatabaseOptions(this IServiceCollection services, IConfiguration configuration)
    {
        // ValidateOnStart runs when the host starts, not when it is built, so `dotnet ef` (which only builds it)
        // still works without a connection string.
        services.AddOptions<DatabaseOptions>()
            .Configure(options => options.ConnectionString = configuration.GetConnectionString("Default"))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();

        return services;
    }
}
