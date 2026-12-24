using Conference.Application.Auth;
using Conference.Application.Presentations;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>Read-only queries about users, projected straight to DTOs.</summary>
public interface IUserQueries
{
    /// <summary>Reads a user's profile.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The profile, or <see langword="null"/> when the user doesn't exist.</returns>
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Reads a Speaker account, for an Admin's upload on their behalf (feature 016, research R5).</summary>
    /// <param name="userId">The account id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The Speaker, or <see langword="null"/> when there's no such account or its level isn't Speaker.</returns>
    Task<SpeakerDto?> GetSpeakerAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Lists every Speaker account, for the Admin's "Upload for a Speaker" (feature 016, FR-008c).</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The Speakers, ordered by last name, then first name.</returns>
    Task<IReadOnlyList<SpeakerDto>> ListSpeakersAsync(CancellationToken cancellationToken);
}
