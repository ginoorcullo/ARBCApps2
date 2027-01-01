namespace Identity.Api.Authentication;

/// <summary>Names of the authorization policies used on controller actions.</summary>
public static class AuthPolicies
{
    /// <summary>Only people with the role <c>Admin</c> in the app <c>hub</c>. An admin of another app isn't one.</summary>
    public const string HubAdminOnly = "HubAdminOnly";
}
