namespace Conference.Api.Authentication;

/// <summary>
/// Names of the authorization policies used on controller actions and the hub. Program.cs builds the two question
/// policies from <c>AccessPermissions</c>, so who may do what is written once, in the Domain (feature 015, research R2).
/// </summary>
public static class AuthPolicies
{
    /// <summary>Only users holding the Admin access level (signup, FR-003; the display content, feature 009).</summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>
    /// Users who may manage the queue and the display switch: <c>AccessPermissions.QueueManagers</c> (Host and Admin).
    /// The name dates from feature 005; its meaning is unchanged (feature 015, research R3).
    /// </summary>
    public const string HostOrAdmin = "HostOrAdmin";

    /// <summary>
    /// Users who may sift the pool: <c>AccessPermissions.PoolSifters</c> (Co-Host, Host and Admin). Reading questions,
    /// the queue and the switch, live updates, and queueing or rejecting a Waiting question (feature 015).
    /// </summary>
    public const string CoHostOrAbove = "CoHostOrAbove";

    /// <summary>
    /// Users who may present: <c>AccessPermissions.Presenters</c> (Speaker and Admin). Uploading, presenting, the
    /// presentation screen and its hub (feature 016).
    /// </summary>
    public const string SpeakerOrAdmin = "SpeakerOrAdmin";
}
