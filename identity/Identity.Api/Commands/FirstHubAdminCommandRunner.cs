using Identity.Application.Setup.CreateFirstHubAdmin;
using MediatR;
using Shared.Domain;

namespace Identity.Api.Commands;

/// <summary>
/// The <c>first-hub-admin</c> command-line mode: makes the first hub admin from the <c>BootstrapAdmin</c> settings and
/// exits, without starting the web server. The password is never printed.
/// </summary>
public static class FirstHubAdminCommandRunner
{
    /// <summary>The command-line argument that selects this mode.</summary>
    public const string Argument = "first-hub-admin";

    /// <summary>The configuration section with the first hub admin's details.</summary>
    public const string SectionName = "BootstrapAdmin";

    /// <summary>Whether the app was started in this mode.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns><see langword="true"/> when <c>first-hub-admin</c> is present.</returns>
    public static bool IsRequested(string[] args) => args.Contains(Argument, StringComparer.OrdinalIgnoreCase);

    /// <summary>Sends <see cref="CreateFirstHubAdminCommand"/> and prints the outcome.</summary>
    /// <param name="services">The built app's services. Only the database connection has to be configured.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <param name="output">Where the outcome goes.</param>
    /// <param name="error">Where problems go.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The process exit code: 0 on success, 1 on failure.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IConfiguration configuration,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        IConfigurationSection section = configuration.GetSection(SectionName);
        CreateFirstHubAdminCommand command = new(
            section["Username"] ?? string.Empty,
            section["FirstName"] ?? string.Empty,
            section["LastName"] ?? string.Empty,
            section["Email"] ?? string.Empty,
            section["Password"] ?? string.Empty);

        using IServiceScope scope = services.CreateScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Result<FirstHubAdminOutcome> result = await sender.Send(command, cancellationToken);

        if (result.IsSuccess)
        {
            await output.WriteLineAsync(result.Value switch
            {
                FirstHubAdminOutcome.AccountCreated => "Account created. It is the first hub admin.",
                FirstHubAdminOutcome.RoleGivenToExistingAccount =>
                    "The existing account is now the first hub admin. Its password and other roles didn't change.",
                _ => "There already is a hub admin. Nothing changed.",
            });
            return 0;
        }

        await error.WriteLineAsync($"Could not make the first hub admin ({result.Error.Code}): {result.Error.Message}");
        foreach (KeyValuePair<string, string[]> field in result.Error.FieldErrors ?? new Dictionary<string, string[]>())
        {
            await error.WriteLineAsync($"  {SectionName}:{field.Key}: {string.Join(" ", field.Value)}");
        }

        return 1;
    }
}
