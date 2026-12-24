using Conference.Application.Presentations;
using Conference.Application.Presentations.ListSpeakers;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Presentations;

/// <summary>The Speaker accounts an Admin can upload for (feature 017, FR-008, research R1).</summary>
public class ListSpeakersQueryHandlerTests
{
    private FakeUserRepository userRepository = null!;

    [SetUp]
    public void SetUp() => userRepository = new FakeUserRepository();

    private static User NewUser(string first, string last, AccessId level) =>
        User.Create(first, last, $"{first.ToLowerInvariant()}@example.com", first.ToLowerInvariant(), level, "hash").Value;

    private Task<Result<IReadOnlyList<SpeakerDto>>> ListAsync() =>
        new ListSpeakersQueryHandler(new FakeUserQueries(userRepository)).Handle(new ListSpeakersQuery(), CancellationToken.None);

    [Test]
    public async Task ReturnsOnlySpeakers_SortedByLastThenFirstName()
    {
        User tan = NewUser("John", "Tan", AccessId.Speaker);
        User santosMaria = NewUser("Maria", "Santos", AccessId.Speaker);
        User santosAna = NewUser("Ana", "Santos", AccessId.Speaker);
        userRepository.Users.AddRange(
        [
            tan,
            NewUser("Ben", "Cruz", AccessId.Host),
            santosMaria,
            NewUser("Lia", "Admin", AccessId.Admin),
            santosAna,
            NewUser("Carl", "Diaz", AccessId.CoHost),
        ]);

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.Select(s => s.Id), Is.EqualTo(new[] { santosAna.Id, santosMaria.Id, tan.Id }));
            Assert.That(result.Value[0], Is.EqualTo(new SpeakerDto(santosAna.Id, "Ana", "Santos")));
        });
    }

    [Test]
    public async Task WithNoSpeakers_IsASuccessfulEmptyList()
    {
        userRepository.Users.Add(NewUser("Ben", "Cruz", AccessId.Host));

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Empty);
        });
    }
}
