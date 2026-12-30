using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Shared.Api;

/// <summary>
/// Turns the <c>PORT</c> setting into the address the API listens on. Render tells a web service which port to use through
/// <c>PORT</c> (default 10000), and its health check fails if the app listens anywhere else. The container image is
/// chiseled and has no shell, so <c>$PORT</c> can't be expanded in an entrypoint script; the app reads it itself
/// instead.
/// </summary>
public static class ListenPort
{
    private const string Key = "PORT";

    /// <summary>Gets the listen address from <c>PORT</c>, if it is set.</summary>
    /// <param name="configuration">The app's configuration; environment variables show up in it unprefixed.</param>
    /// <returns>
    /// <c>http://0.0.0.0:&lt;PORT&gt;</c>, or <see langword="null"/> when <c>PORT</c> is unset or blank (local runs,
    /// tests), so the usual ASP.NET Core settings apply.
    /// </returns>
    /// <exception cref="InvalidOperationException"><c>PORT</c> is set but isn't a whole number from 1 to 65535.</exception>
    public static string? GetUrl(IConfiguration configuration)
    {
        string? value = configuration[Key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // NumberStyles.None: digits only, so "+80", "-1" or " 80" are refused rather than quietly accepted.
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                $"{Key} must be a whole number from 1 to 65535 (Render sets it). Got '{value}'.");
        }

        // Plain http: Render's proxy terminates TLS and forwards to the container over http.
        return $"http://0.0.0.0:{port}";
    }
}
