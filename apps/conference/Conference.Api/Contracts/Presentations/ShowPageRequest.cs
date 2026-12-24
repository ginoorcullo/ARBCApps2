using Conference.Application.Presentations.ShowPresentationPage;

namespace Conference.Api.Contracts.Presentations;

/// <summary>Body of <c>PUT /api/conference/presentations/screen</c>: start presenting, turn a page or take over (feature 016).</summary>
/// <param name="PresentationId">The presentation to show.</param>
/// <param name="PageNumber">The page to show, from 1.</param>
/// <remarks>Nullable so a missing field reaches the validator and answers in the contract's format (CLAUDE.md).</remarks>
public sealed record ShowPageRequest(Guid? PresentationId, int? PageNumber)
{
    /// <summary>Turns the request into its command.</summary>
    /// <returns>The command.</returns>
    public ShowPresentationPageCommand ToCommand() => new(PresentationId, PageNumber);
}
