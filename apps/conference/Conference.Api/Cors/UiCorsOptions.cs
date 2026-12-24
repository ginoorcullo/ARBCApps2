namespace Conference.Api.Cors;

/// <summary>
/// The <c>Cors</c> settings: which web app origins may call the API from a browser (feature 006, research R10).
/// Named <c>UiCorsOptions</c> because ASP.NET Core already has a <c>CorsOptions</c> class, which this one feeds.
/// </summary>
public sealed record UiCorsOptions
{
    /// <summary>The configuration section these settings bind to.</summary>
    public const string SectionName = "Cors";

    /// <summary>The name of the CORS policy built from these settings.</summary>
    public const string PolicyName = "Ui";

    /// <summary>
    /// Origins allowed to call the API from a browser, for example <c>https://arbc-askus.netlify.app</c>. Each is
    /// scheme, host and optional port, with no path. Set on Render with <c>Cors__AllowedOrigins__0</c>, <c>__1</c>, ...
    /// </summary>
    public string[] AllowedOrigins { get; init; } = [];
}
