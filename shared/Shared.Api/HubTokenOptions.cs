namespace Shared.Api;

/// <summary>
/// The <c>HubToken</c> settings: which access tokens an API trusts. Nothing in here is secret. An API holds only public
/// keys, which can check a token but can't make one.
/// </summary>
public sealed record HubTokenOptions
{
    /// <summary>The configuration section these settings bind to.</summary>
    public const string SectionName = "HubToken";

    /// <summary>
    /// Which hub made the token. Local, testing and production each have their own value, so a token from one is
    /// refused by the others.
    /// </summary>
    public string Issuer { get; init; } = "";

    /// <summary>
    /// The public keys to trust, each as Base64 of its standard form (SubjectPublicKeyInfo). There are two only while a
    /// key is being replaced. Set on Render with <c>HubToken__PublicKeys__0</c>, <c>__1</c>, ...
    /// </summary>
    public string[] PublicKeys { get; init; } = [];
}
