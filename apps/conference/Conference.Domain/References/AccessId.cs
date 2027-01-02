namespace Conference.Domain.References;

/// <summary>
/// The roles someone can have in Conference. Identity gives them, and the access token holds the name, so a name here must
/// stay the same as in identity. The order is not a ranking: what each role may do comes from <see cref="AccessPermissions"/>.
/// </summary>
public enum AccessId
{
    /// <summary>Full control of the app.</summary>
    Admin = 1,

    /// <summary>Reviews the pool and runs the queue and the display.</summary>
    Host = 2,

    /// <summary>Asks questions; never signs in.</summary>
    Guest = 3,

    /// <summary>Helps the Host sift the pool: queues and rejects waiting questions; sees the queue read-only (feature 015).</summary>
    CoHost = 4,

    /// <summary>Uploads and shows their own presentation (feature 016).</summary>
    Speaker = 5,
}
