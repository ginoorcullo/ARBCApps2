namespace Shared.Domain;

/// <summary>
/// The reserved identity recorded as creator or updater for seed data and for work done without a signed-in user.
/// It is a known value with no user row behind it.
/// </summary>
public static class SystemIdentity
{
    /// <summary>The reserved system identifier, <c>00000000-0000-0000-0000-000000000001</c>.</summary>
    public static readonly Guid Id = new("00000000-0000-0000-0000-000000000001");
}
