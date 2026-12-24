using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.GetPresentationPage;

/// <summary>One page picture (feature 016, FR-017).</summary>
/// <param name="PresentationId">The presentation.</param>
/// <param name="PageNumber">The page, from 1.</param>
public sealed record GetPresentationPageQuery(Guid PresentationId, int PageNumber) : IRequest<Result<PresentationPageDto>>;

/// <summary>Reads the page, if the caller may (their own, any for an Admin, or the one on screen).</summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="store">Holds the pages.</param>
public sealed class GetPresentationPageQueryHandler(ICurrentUser currentUser, IPresentationStore store)
    : IRequestHandler<GetPresentationPageQuery, Result<PresentationPageDto>>
{
    /// <inheritdoc />
    public async Task<Result<PresentationPageDto>> Handle(GetPresentationPageQuery request, CancellationToken cancellationToken) =>
        (await store.GetPageAsync(request.PresentationId, request.PageNumber, currentUser.ToCaller(), cancellationToken)).Result;
}
