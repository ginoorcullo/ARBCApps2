using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.ListSpeakers;

/// <summary>
/// Every Speaker account, sorted by last then first name, for an Admin's upload on their behalf (feature 017, FR-008).
/// Admins only: the controller's policy says so.
/// </summary>
public sealed record ListSpeakersQuery : IRequest<Result<IReadOnlyList<SpeakerDto>>>;

/// <summary>Reads the Speaker accounts. Never fails: no Speakers is an empty list.</summary>
/// <param name="users">Reads user accounts.</param>
public sealed class ListSpeakersQueryHandler(IUserQueries users)
    : IRequestHandler<ListSpeakersQuery, Result<IReadOnlyList<SpeakerDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SpeakerDto>>> Handle(ListSpeakersQuery request, CancellationToken cancellationToken) =>
        Result.Success(await users.ListSpeakersAsync(cancellationToken));
}
