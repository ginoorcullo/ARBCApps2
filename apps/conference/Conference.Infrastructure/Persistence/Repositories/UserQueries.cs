using Conference.Application.Abstractions.Persistence;
using Conference.Application.Auth;
using Conference.Application.Presentations;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>Read-only user queries, projected straight to DTOs (no tracking, no password column read).</summary>
/// <param name="context">The database context.</param>
public sealed class UserQueries(ConferenceDbContext context) : IUserQueries
{
    /// <inheritdoc />
    public async Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        ProfileRow? row = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new ProfileRow(u.Id, u.FirstName, u.LastName, u.Email, u.Username, u.AccessId))
            .SingleOrDefaultAsync(cancellationToken);

        // The enum name is built in memory, because EF can't translate AccessId.ToString() to SQL.
        return row is null
            ? null
            : new UserProfileDto(row.Id, row.FirstName, row.LastName, row.Email, row.Username, row.AccessId.ToString());
    }

    /// <inheritdoc />
    public Task<SpeakerDto?> GetSpeakerAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.AccessId == AccessId.Speaker)
            .Select(u => new SpeakerDto(u.Id, u.FirstName, u.LastName))
            .SingleOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SpeakerDto>> ListSpeakersAsync(CancellationToken cancellationToken) =>
        await context.Users
            .AsNoTracking()
            .Where(u => u.AccessId == AccessId.Speaker)
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .Select(u => new SpeakerDto(u.Id, u.FirstName, u.LastName))
            .ToListAsync(cancellationToken);

    private sealed record ProfileRow(Guid Id, string FirstName, string LastName, string Email, string Username, AccessId AccessId);
}
