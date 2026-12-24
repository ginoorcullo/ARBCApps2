using Conference.Application.Auth;
using Conference.Application.Presentations;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;

namespace Conference.IntegrationTests.Database;

/// <summary>User Story 1: sign-in lookups ignore letter case; the profile has no password data.</summary>
public class UserRepositoryTests : DatabaseTestBase
{
    private async Task<User> SaveUserAsync(AccessId accessId = AccessId.Host)
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "Ana", accessId, "stored-hash").Value;
        ConferenceDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    [TestCase("ANA@EXAMPLE.COM")]
    [TestCase("ana")]
    public async Task GetByLoginAsync_IgnoresCaseAndIncludesDetails(string login)
    {
        User saved = await SaveUserAsync();

        User? found = await new UserRepository(NewContext()).GetByLoginAsync(login, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found?.Id, Is.EqualTo(saved.Id));
            Assert.That(found?.Details.Password, Is.EqualTo("stored-hash"));
        });
    }

    [Test]
    public async Task GetByLoginAsync_UnknownLogin_ReturnsNull()
    {
        await SaveUserAsync();

        Assert.That(await new UserRepository(NewContext()).GetByLoginAsync("nobody", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task AnyAdminAsync_FalseThenTrue()
    {
        Assert.That(await new UserRepository(NewContext()).AnyAdminAsync(CancellationToken.None), Is.False);

        await SaveUserAsync(AccessId.Admin);

        Assert.That(await new UserRepository(NewContext()).AnyAdminAsync(CancellationToken.None), Is.True);
    }

    [Test]
    public async Task EmailAndUsernameExistsAsync_IgnoreCase()
    {
        await SaveUserAsync();
        UserRepository repository = new(NewContext());

        bool emailOtherCase = await repository.EmailExistsAsync("ANA@example.com", CancellationToken.None);
        bool emailUnknown = await repository.EmailExistsAsync("ben@example.com", CancellationToken.None);
        bool usernameOtherCase = await repository.UsernameExistsAsync("ANA", CancellationToken.None);
        bool usernameUnknown = await repository.UsernameExistsAsync("ben", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(emailOtherCase, Is.True);
            Assert.That(emailUnknown, Is.False);
            Assert.That(usernameOtherCase, Is.True);
            Assert.That(usernameUnknown, Is.False);
        });
    }

    [Test]
    public async Task GetProfileAsync_ReturnsAccessLevelName()
    {
        User saved = await SaveUserAsync();

        UserProfileDto? profile = await new UserQueries(NewContext()).GetProfileAsync(saved.Id, CancellationToken.None);

        Assert.That(profile, Is.EqualTo(new UserProfileDto(saved.Id, "Ana", "Reyes", "ana@example.com", "Ana", "Host")));
    }

    private async Task<User> SaveNamedUserAsync(string firstName, string lastName, AccessId accessId)
    {
        string username = $"{firstName}{lastName}".ToLowerInvariant();
        User user = User.Create(firstName, lastName, $"{username}@example.com", username, accessId, "stored-hash").Value;
        ConferenceDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    [Test]
    public async Task GetSpeakerAsync_FindsOnlySpeakers()
    {
        User speaker = await SaveNamedUserAsync("Maria", "Santos", AccessId.Speaker);
        User host = await SaveNamedUserAsync("Ben", "Cruz", AccessId.Host);
        UserQueries queries = new(NewContext());

        SpeakerDto? found = await queries.GetSpeakerAsync(speaker.Id, CancellationToken.None);
        SpeakerDto? notASpeaker = await queries.GetSpeakerAsync(host.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.EqualTo(new SpeakerDto(speaker.Id, "Maria", "Santos")));
            Assert.That(notASpeaker, Is.Null);
        });
    }

    [Test]
    public async Task ListSpeakersAsync_OrdersByLastThenFirstName_AndSkipsOtherLevels()
    {
        await SaveNamedUserAsync("Maria", "Santos", AccessId.Speaker);
        await SaveNamedUserAsync("Ana", "Cruz", AccessId.Speaker);
        await SaveNamedUserAsync("Ben", "Cruz", AccessId.Speaker);
        await SaveNamedUserAsync("Carl", "Abad", AccessId.Admin);

        IReadOnlyList<SpeakerDto> speakers = await new UserQueries(NewContext()).ListSpeakersAsync(CancellationToken.None);

        Assert.That(speakers.Select(speaker => speaker.FullName), Is.EqualTo(new[] { "Ana Cruz", "Ben Cruz", "Maria Santos" }));
    }
}
