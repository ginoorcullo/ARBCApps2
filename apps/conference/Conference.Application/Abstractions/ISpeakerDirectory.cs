using Conference.Application.Presentations;
using Shared.Domain;

namespace Conference.Application.Abstractions;

/// <summary>Who the Speakers are. Conference has no accounts of its own, so the names come from identity.</summary>
public interface ISpeakerDirectory
{
    /// <summary>Lists everyone who is a Speaker in Conference.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The Speakers, ordered by last name, then first name; or <c>Speakers.Unavailable</c> when identity doesn't give a
    /// usable answer.
    /// </returns>
    Task<Result<IReadOnlyList<SpeakerDto>>> ListSpeakersAsync(CancellationToken cancellationToken);
}
