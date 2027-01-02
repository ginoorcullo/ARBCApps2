namespace Conference.Application.Abstractions;

/// <summary>What the hub calls this app.</summary>
public static class HubApp
{
    /// <summary>
    /// Conference's code in identity's list of apps. It is part of the role claim in the access token
    /// (<c>role.conference</c>) and of identity's addresses.
    /// </summary>
    public const string Code = "conference";
}
