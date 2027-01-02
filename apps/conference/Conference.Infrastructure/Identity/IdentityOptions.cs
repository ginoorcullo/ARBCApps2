namespace Conference.Infrastructure.Identity;

/// <summary>
/// The <c>Identity</c> settings: where the hub's identity service is. Conference only asks it who the Speakers are. It
/// checks access tokens by itself, with the public key from the <c>HubToken</c> settings.
/// </summary>
public sealed class IdentityOptions
{
    /// <summary>The configuration section these settings bind to.</summary>
    public const string SectionName = "Identity";

    /// <summary>Identity's address, for example <c>https://identity.example.com</c>. Set on Render with <c>Identity__BaseUrl</c>.</summary>
    public string BaseUrl { get; init; } = "";
}
