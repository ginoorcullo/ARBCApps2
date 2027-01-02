using Conference.Application.Presentations;
using Conference.Application.Presentations.ListSpeakers;
using Conference.Domain.Presentations;
using Conference.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Conference.UnitTests.Application.Presentations;

/// <summary>The Speakers an Admin can upload for (feature 017, FR-008, research R1).</summary>
public class ListSpeakersQueryHandlerTests
{
    private FakeSpeakerDirectory speakers = null!;

    [SetUp]
    public void SetUp() => speakers = new FakeSpeakerDirectory();

    private Task<Result<IReadOnlyList<SpeakerDto>>> ListAsync() =>
        new ListSpeakersQueryHandler(speakers).Handle(new ListSpeakersQuery(), CancellationToken.None);

    [Test]
    public async Task ReturnsTheSpeakers_InIdentitysOrder()
    {
        SpeakerDto ana = new(Guid.NewGuid(), "Ana", "Santos");
        SpeakerDto john = new(Guid.NewGuid(), "John", "Tan");
        speakers.Speakers.AddRange([ana, john]);

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.EqualTo(new[] { ana, john }));
    }

    [Test]
    public async Task WithNoSpeakers_IsASuccessfulEmptyList()
    {
        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.Empty);
        });
    }

    [Test]
    public async Task IdentityAway_IsUnavailable_NotAnEmptyList()
    {
        speakers.Failure = SpeakerErrors.Unavailable;

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.That(result.Error, Is.EqualTo(SpeakerErrors.Unavailable));
    }
}
