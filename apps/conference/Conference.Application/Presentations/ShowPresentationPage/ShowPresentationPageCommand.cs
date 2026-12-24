using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.ShowPresentationPage;

/// <summary>
/// Starts presenting, turns a page or takes over the screens: the same state change (feature 016, research R7).
/// </summary>
/// <param name="PresentationId">The presentation to show.</param>
/// <param name="PageNumber">The page to show, from 1.</param>
public sealed record ShowPresentationPageCommand(Guid? PresentationId, int? PageNumber) : IRequest<Result<ScreenSnapshot>>;
