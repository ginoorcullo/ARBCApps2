using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Conference.Infrastructure.Identity;

/// <summary>
/// Checks the <c>Identity</c> settings when the app starts. Messages name the setting and never show its value, in case
/// something else was pasted there by mistake.
/// </summary>
/// <param name="environment">The hosting environment: plain http is only allowed in Development.</param>
public sealed class IdentityOptionsValidator(IHostEnvironment environment) : IValidateOptions<IdentityOptions>
{
    private const string Key = "Identity:BaseUrl";

    /// <summary>Checks the address.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or the reason why the address can't be used.</returns>
    public ValidateOptionsResult Validate(string? name, IdentityOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return ValidateOptionsResult.Fail($"{Key} is not set. Set it with the Identity__BaseUrl environment variable on the host.");
        }

        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.PathAndQuery != "/"
            || uri.Fragment.Length > 0
            || uri.UserInfo.Length > 0)
        {
            return ValidateOptionsResult.Fail($"{Key} must be an address without a path, such as https://identity.example.com.");
        }

        // The caller's access token travels with every request, so it must be encrypted on its way.
        if (uri.Scheme != Uri.UriSchemeHttps && !environment.IsDevelopment())
        {
            return ValidateOptionsResult.Fail($"{Key} must use https outside Development.");
        }

        return ValidateOptionsResult.Success;
    }
}
