namespace Conference.Domain.Common;

/// <summary>
/// The kind of an expected failure. The API maps each kind to a response status; lower layers never see HTTP.
/// </summary>
public enum ErrorType
{
    /// <summary>The input breaks a rule (the default).</summary>
    Validation = 0,

    /// <summary>The caller isn't (or can't be confirmed as) a signed-in user.</summary>
    Unauthorized = 1,

    /// <summary>The caller is signed in but not allowed to do this.</summary>
    Forbidden = 2,

    /// <summary>The thing asked for doesn't exist.</summary>
    NotFound = 3,

    /// <summary>The change clashes with existing data (for example a duplicate email).</summary>
    Conflict = 4,

    /// <summary>The caller must wait before trying again (for example a locked account).</summary>
    TooManyRequests = 5,

    /// <summary>A service the request depends on can't be reached; try again later.</summary>
    Unavailable = 6,
}
