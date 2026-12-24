namespace Conference.Api.RateLimiting;

/// <summary>
/// The <c>QuestionSubmitLimits</c> settings: how many questions may be sent per guest and per network within one
/// sliding window (feature 007, research R4). The defaults suit events of up to about 100 guests; raise
/// <see cref="PerNetworkPermitLimit"/> for a bigger audience. On Render: <c>QuestionSubmitLimits__PerGuestPermitLimit</c>,
/// and so on.
/// </summary>
public sealed record QuestionSubmitLimitOptions
{
    /// <summary>The configuration section these settings bind to.</summary>
    public const string SectionName = "QuestionSubmitLimits";

    /// <summary>Questions one guest (one <c>X-Guest-Id</c> within one network) may send per window.</summary>
    public int PerGuestPermitLimit { get; init; } = 5;

    /// <summary>
    /// Questions one network (an IPv4 address or an IPv6 /64) may send per window, all guests together. Many guests
    /// can share one address: the venue Wi-Fi, or a mobile carrier's shared addresses.
    /// </summary>
    public int PerNetworkPermitLimit { get; init; } = 60;

    /// <summary>Length of the sliding window, in seconds.</summary>
    public int WindowSeconds { get; init; } = 60;
}
