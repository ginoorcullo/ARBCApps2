using Conference.Application.Auth.CreateFirstAdmin;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Api.Commands;

/// <summary>
/// The <c>seed-admin</c> command-line mode (research R12): creates the first Admin from the <c>BootstrapAdmin</c>
/// settings and exits, without starting the web server. The password is never printed.
/// </summary>
public static class SeedAdminCommandRunner
{
    /// <summary>The command-line argument that selects this mode.</summary>
    public const string Argument = "seed-admin";

    /// <summary>The configuration section with the first Admin's details.</summary>
    public const string SectionName = "BootstrapAdmin";

    /// <summary>Whether the app was started in this mode.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns><see langword="true"/> when <c>seed-admin</c> is present.</returns>
    public static bool IsRequested(string[] args) => args.Contains(Argument, StringComparer.OrdinalIgnoreCase);

    /// <summary>Sends <see cref="CreateFirstAdminCommand"/> and prints the outcome.</summary>
    /// <param name="services">The built app's services.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The process exit code: 0 on success, 1 on failure.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken)
    {
        IConfigurationSection section = configuration.GetSection(SectionName);
        CreateFirstAdminCommand command = new(
            section["FirstName"] ?? string.Empty,
            section["LastName"] ?? string.Empty,
            section["Email"] ?? string.Empty,
            section["Username"] ?? string.Empty,
            section["Password"] ?? string.Empty);

        using IServiceScope scope = services.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Result<FirstAdminOutcome> result = await sender.Send(command, cancellationToken);

        if (result.IsSuccess)
        {
            Console.WriteLine(result.Value == FirstAdminOutcome.Created
                ? "Admin created."
                : "An Admin already exists; nothing was created.");
            return 0;
        }

        Console.Error.WriteLine($"Could not create the Admin ({result.Error.Code}): {result.Error.Message}");
        foreach (KeyValuePair<string, string[]> field in result.Error.FieldErrors ?? new Dictionary<string, string[]>())
        {
            Console.Error.WriteLine($"  {SectionName}:{field.Key}: {string.Join(" ", field.Value)}");
        }

        return 1;
    }
}
