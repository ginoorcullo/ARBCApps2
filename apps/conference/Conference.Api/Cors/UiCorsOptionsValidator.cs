using Microsoft.Extensions.Options;

namespace Conference.Api.Cors;

/// <summary>
/// Checks <c>Cors:AllowedOrigins</c> when the app starts (feature 006, contracts/cors.md). A bad list stops the API
/// with a clear message, instead of failing later as a silent "can't reach the server" in the browser. Messages name
/// the setting and the bad entry only; origins aren't secret.
/// </summary>
/// <param name="environment">The hosting environment; the rules are stricter outside Development.</param>
public sealed class UiCorsOptionsValidator(IHostEnvironment environment) : IValidateOptions<UiCorsOptions>
{
    private const string Key = "Cors:AllowedOrigins";

    /// <summary>Checks every allowed origin, and the list as a whole.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or one failure message per problem.</returns>
    public ValidateOptionsResult Validate(string? name, UiCorsOptions options)
    {
        List<string> failures = [];
        // Plain http is fine for localhost during development; a hosted app is always served over https, and an
        // http entry there would mean a typo or a downgrade.
        bool httpAllowed = environment.IsDevelopment();

        if (!httpAllowed && options.AllowedOrigins.Length == 0)
        {
            failures.Add($"{Key} must contain at least one origin outside Development (the web app's https address). Set Cors__AllowedOrigins__0 on the host.");
        }

        foreach (string entry in options.AllowedOrigins)
        {
            if (OriginProblem(entry, httpAllowed) is string problem)
            {
                failures.Add($"{Key} entry '{entry}' {problem}");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static string? OriginProblem(string entry, bool httpAllowed)
    {
        if (entry.Contains('*'))
        {
            return "is not allowed: wildcards would let any site call the API.";
        }

        if (!Uri.TryCreate(entry, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return "must be an absolute http or https address, such as https://arbc-askus.netlify.app.";
        }

        if (uri.AbsolutePath != "/" || entry.EndsWith('/') || uri.Query.Length > 0 || uri.Fragment.Length > 0)
        {
            return "must be an origin only: scheme, host and optional port, with no path, query or trailing slash.";
        }

        if (uri.Scheme == Uri.UriSchemeHttp && !httpAllowed)
        {
            return "must use https outside Development.";
        }

        return null;
    }
}
