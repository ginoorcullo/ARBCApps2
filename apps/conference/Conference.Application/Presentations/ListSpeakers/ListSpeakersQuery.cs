using Conference.Application.Abstractions;
using MediatR;
using Shared.Domain;

namespace Conference.Application.Presentations.ListSpeakers;

/// <summary>
/// Everyone who is a Speaker in Conference, sorted by last then first name, for an Admin's upload on their behalf
/// (feature 017, FR-008). Admins only: the controller's policy says so.
/// </summary>
public sealed record ListSpeakersQuery : IRequest<Result<IReadOnlyList<SpeakerDto>>>;

/// <summary>
/// Passes on the list from identity. No Speakers is an empty list; it only fails when identity gives no usable answer.
/// </summary>
/// <param name="speakers">Knows who the Speakers are.</param>
public sealed class ListSpeakersQueryHandler(ISpeakerDirectory speakers)
    : IRequestHandler<ListSpeakersQuery, Result<IReadOnlyList<SpeakerDto>>>
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SpeakerDto>>> Handle(ListSpeakersQuery request, CancellationToken cancellationToken) =>
        speakers.ListSpeakersAsync(cancellationToken);
}
