using System.Net;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Identity;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Shared.Domain;

namespace Conference.IntegrationTests.Infrastructure.Identity;

/// <summary>What Conference asks identity, and what it makes of every kind of answer.</summary>
public class IdentitySpeakerDirectoryTests
{
    private const string Token = "the-callers-own-token";

    private FakeIdentity _identity = null!; // Assigned in SetUp before each test, like the two below.
    private HttpClient _client = null!;
    private CapturingLogger<IdentitySpeakerDirectory> _logger = null!;

    [SetUp]
    public void SetUp()
    {
        _identity = new FakeIdentity();
        _client = new HttpClient(_identity) { BaseAddress = new Uri("https://identity.example.test") };
        _logger = new CapturingLogger<IdentitySpeakerDirectory>();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _identity.Dispose();
    }

    private Task<Result<IReadOnlyList<SpeakerDto>>> ListAsync(CancellationToken cancellationToken = default) =>
        new IdentitySpeakerDirectory(_client, new CallerToken(Token), _logger).ListSpeakersAsync(cancellationToken);

    private void AssertUnavailable(Result<IReadOnlyList<SpeakerDto>> result, string logged)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo(SpeakerErrors.Unavailable));
            Assert.That(_logger.Entries, Has.Count.EqualTo(1));
            Assert.That(_logger.Entries.Select(entry => entry.Message), Has.All.Contains(logged));
            Assert.That(_logger.Entries.Select(entry => entry.Message), Has.None.Contains(Token));
        });
    }

    [Test]
    public async Task AsksForTheSpeakersOfConference_AsTheCaller()
    {
        SpeakerDto ana = new(Guid.NewGuid(), "Ana", "Santos");
        SpeakerDto john = new(Guid.NewGuid(), "John", "Tan");
        _identity.HasSpeakers(ana, john);

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.That(result.IsSuccess, Is.True);
        IdentityRequest asked = _identity.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(new[] { ana, john }));
            Assert.That(asked.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(asked.Address?.ToString(), Is.EqualTo("https://identity.example.test/api/identity/apps/conference/people?role=Speaker"));
            Assert.That(asked.Authorization, Is.EqualTo($"Bearer {Token}"));
            Assert.That(_logger.Entries, Is.Empty);
        });
    }

    [Test]
    public async Task NobodyIsASpeaker_IsAnEmptyList()
    {
        _identity.HasSpeakers();

        Result<IReadOnlyList<SpeakerDto>> result = await ListAsync();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.Empty);
    }

    [TestCase(HttpStatusCode.NoContent)]
    [TestCase(HttpStatusCode.Redirect)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task AnyStatusButOk_IsUnavailable_AndTheLogSaysWhich(HttpStatusCode status)
    {
        // A list in the body, so only the status can be the reason.
        _identity.Answers(status, "[]");

        AssertUnavailable(await ListAsync(), logged: $" {(int)status} ");
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("<html>Waking up</html>")]
    [TestCase("""{ "title": "Not a list" }""")]
    [TestCase("[{}]")]
    [TestCase("""[{ "id": "not-an-id", "firstName": "Ana", "lastName": "Santos" }]""")]
    [TestCase("""[{ "id": "6f0c1d9e-3c0f-4a53-9d0c-5b1a4f1f2b3c", "firstName": "Ana" }]""")]
    [TestCase("""[{ "id": "6f0c1d9e-3c0f-4a53-9d0c-5b1a4f1f2b3c", "firstName": null, "lastName": "Santos" }]""")]
    public async Task UnreadableList_IsUnavailable(string body)
    {
        _identity.Answers(HttpStatusCode.OK, body);

        AssertUnavailable(await ListAsync(), logged: "list of Speakers");
    }

    [Test]
    public async Task OutOfReach_IsUnavailable_AndTheLogSaysWhy()
    {
        AssertUnavailable(await ListAsync(), logged: nameof(HttpRequestError.ConnectionError));
    }

    [Test]
    public async Task NoAnswerWithinTheLimit_IsUnavailable()
    {
        _client.Timeout = TimeSpan.FromMilliseconds(100);
        _identity.Answer = NeverAsync;

        AssertUnavailable(await ListAsync(), logged: "didn't answer within");
    }

    [Test]
    public void TheCallerGoesAway_IsNotAnAnswerFromIdentity()
    {
        _identity.Answer = NeverAsync;
        using CancellationTokenSource caller = new(TimeSpan.FromMilliseconds(100));

        Assert.That(async () => await ListAsync(caller.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(_logger.Entries, Is.Empty);
    }

    private static async Task<HttpResponseMessage> NeverAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("The wait above only ends by being cancelled.");
    }

    private sealed record CallerToken(string? Value) : ICallerAccessToken;
}
