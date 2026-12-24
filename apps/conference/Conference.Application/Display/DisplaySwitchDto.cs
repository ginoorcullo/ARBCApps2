namespace Conference.Application.Display;

/// <summary>The display switch's position (FR-021).</summary>
/// <param name="IsLive">Whether the display is live.</param>
public sealed record DisplaySwitchDto(bool IsLive);
