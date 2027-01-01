using FluentValidation;
using Identity.Application.Accounts;
using Identity.Application.Auth;
using Microsoft.Extensions.DependencyInjection;
using Shared.Application;

namespace Identity.Application;

/// <summary>
/// Registers the Application layer's services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the MediatR handlers in this assembly, the validation step that runs before each handler, and every
    /// FluentValidation validator in this assembly.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<SessionTokenFactory>();
        services.AddScoped<HubAdminGuard>();

        return services;
    }
}
