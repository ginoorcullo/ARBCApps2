using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.GetPresentationScreen;

/// <summary>
/// What the presentation screens show (feature 016). Screens read it on connecting, every 2 s without a connection,
/// and every 10 minutes with one; it never touches the database (FR-021).
/// </summary>
public sealed record GetPresentationScreenQuery : IRequest<Result<ScreenSnapshot>>;

/// <summary>Reads the screen state.</summary>
/// <param name="store">Holds the screen state.</param>
public sealed class GetPresentationScreenQueryHandler(IPresentationStore store)
    : IRequestHandler<GetPresentationScreenQuery, Result<ScreenSnapshot>>
{
    /// <inheritdoc />
    public async Task<Result<ScreenSnapshot>> Handle(GetPresentationScreenQuery request, CancellationToken cancellationToken) =>
        (await store.GetScreenAsync(cancellationToken)).Result;
}
