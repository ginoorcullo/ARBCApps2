using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.ListPresentations;

/// <summary>The presentations the caller may see: all for an Admin (FR-008b), their own for a Speaker (feature 016).</summary>
public sealed record ListPresentationsQuery : IRequest<Result<IReadOnlyList<PresentationDto>>>;

/// <summary>Reads the list. Never notifies; a clean-up it triggers is reported by the next command.</summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="store">Holds the presentations.</param>
public sealed class ListPresentationsQueryHandler(ICurrentUser currentUser, IPresentationStore store)
    : IRequestHandler<ListPresentationsQuery, Result<IReadOnlyList<PresentationDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PresentationDto>>> Handle(ListPresentationsQuery request, CancellationToken cancellationToken) =>
        (await store.ListAsync(currentUser.ToCaller(), cancellationToken)).Result;
}
