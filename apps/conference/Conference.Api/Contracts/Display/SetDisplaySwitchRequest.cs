using Conference.Application.Display.SetDisplaySwitch;

namespace Conference.Api.Contracts.Display;

/// <summary>Body of <c>PUT /api/conference/display/switch</c>.</summary>
/// <param name="IsLive"><see langword="true"/> to go live, <see langword="false"/> to go off.</param>
/// <remarks>
/// Nullable so a missing field reaches the validator (400 in the contract's format) instead of silently meaning
/// "off". It passes through to the command as is (see <see cref="SetDisplaySwitchCommand"/>).
/// </remarks>
public sealed record SetDisplaySwitchRequest(bool? IsLive)
{
    /// <summary>Turns the request into its command.</summary>
    /// <returns>The command.</returns>
    public SetDisplaySwitchCommand ToCommand() => new(IsLive);
}
