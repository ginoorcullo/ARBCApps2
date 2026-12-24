using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Display.GetDisplaySwitch;

/// <summary>A host checks whether the display is live (FR-021, US5-8).</summary>
public sealed record GetDisplaySwitchQuery : IRequest<Result<DisplaySwitchDto>>;
