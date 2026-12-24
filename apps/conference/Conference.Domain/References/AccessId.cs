namespace Conference.Domain.References;

/// <summary>
/// Access levels. Values match the fixed ids in the <c>reference.Access</c> table, and never change. The order is not
/// a ranking: what each level may do comes from <see cref="AccessPermissions"/>.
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

    /// <summary>Reserved for the Speaker feature; grants nothing yet (feature 015).</summary>
    Speaker = 5,
}
