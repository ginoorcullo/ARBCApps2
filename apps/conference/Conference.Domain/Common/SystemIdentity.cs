namespace Conference.Domain.Common;

/// <summary>
/// The reserved identity recorded as creator or updater for seed data and for anonymous guests.
/// It is a known value with no user row behind it (FR-024).
/// </summary>
public static class SystemIdentity
{
    /// <summary>The reserved system identifier, <c>00000000-0000-0000-0000-000000000001</c>.</summary>
    public static readonly Guid Id = new("00000000-0000-0000-0000-000000000001");
}
