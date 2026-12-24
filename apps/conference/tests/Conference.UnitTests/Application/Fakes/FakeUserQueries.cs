using Conference.Application.Abstractions.Persistence;
using Conference.Application.Auth;
using Conference.Application.Presentations;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Projects profiles and Speakers from a <see cref="FakeUserRepository"/>.</summary>
/// <param name="users">The users to read.</param>
public sealed class FakeUserQueries(FakeUserRepository users) : IUserQueries
{
    /// <summary>How many Speaker lookups were made (feature 016: a Speaker's own upload makes none).</summary>
    public int SpeakerLookups { get; private set; }

    /// <inheritdoc />
    public Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(users.Users
            .Where(user => user.Id == userId)
            .Select(user => new UserProfileDto(user.Id, user.FirstName, user.LastName, user.Email, user.Username, user.AccessId.ToString()))
            .SingleOrDefault());

    /// <inheritdoc />
    public Task<SpeakerDto?> GetSpeakerAsync(Guid userId, CancellationToken cancellationToken)
    {
        SpeakerLookups++;
        return Task.FromResult(users.Users
            .Where(user => user.Id == userId && user.AccessId == AccessId.Speaker)
            .Select(user => new SpeakerDto(user.Id, user.FirstName, user.LastName))
            .SingleOrDefault());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SpeakerDto>> ListSpeakersAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SpeakerDto>>(users.Users
            .Where(user => user.AccessId == AccessId.Speaker)
            .OrderBy(user => user.LastName)
            .ThenBy(user => user.FirstName)
            .Select(user => new SpeakerDto(user.Id, user.FirstName, user.LastName))
            .ToList());
}
