using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Shared.Api;

/// <summary>Registers <see cref="UiCorsOptions"/> together with its startup check.</summary>
public static class UiCorsOptionsExtensions
{
    /// <summary>
    /// Reads <c>Cors:AllowedOrigins</c> into <see cref="UiCorsOptions"/> and stops the app from starting when the list is
    /// bad (<see cref="UiCorsOptionsValidator"/>). The app still defines its own CORS policy, because the methods and
    /// headers a browser may send differ per app.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddUiCorsOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<UiCorsOptions>()
            .Bind(configuration.GetSection(UiCorsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<UiCorsOptions>, UiCorsOptionsValidator>();

        return services;
    }
}
