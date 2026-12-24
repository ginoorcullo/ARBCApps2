using Conference.Application.Display;

namespace Conference.Api.Contracts.Display;

/// <summary>The display switch's position.</summary>
/// <param name="IsLive">Whether the display is live.</param>
public sealed record DisplaySwitchResponse(bool IsLive)
{
    /// <summary>Maps the Application DTO to the response.</summary>
    /// <param name="dto">The DTO.</param>
    /// <returns>The response.</returns>
    public static DisplaySwitchResponse From(DisplaySwitchDto dto) => new(dto.IsLive);
}
