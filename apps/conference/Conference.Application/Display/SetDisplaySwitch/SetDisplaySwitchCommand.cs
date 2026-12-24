using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Display.SetDisplaySwitch;

/// <summary>A host turns the display live or off (FR-021).</summary>
/// <param name="IsLive">
/// <see langword="true"/> for live, <see langword="false"/> for off. Nullable on purpose, unlike feature 004's
/// commands: a <see langword="bool"/> has no "empty" value, so defaulting a missing field would turn the display off
/// without an error. The validator refuses <see langword="null"/>, and the handler reads the value only after it.
/// </param>
public sealed record SetDisplaySwitchCommand(bool? IsLive) : IRequest<Result<DisplaySwitchDto>>;
