using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Application.Presentations.AddPresentationPage;
using Conference.Application.Presentations.CancelPresentationUpload;
using Conference.Application.Presentations.CompletePresentationUpload;
using Conference.Application.Presentations.StartPresentationUpload;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Presentations;
using Conference.Domain.References;
using Shared.Application;
using Shared.Domain;

namespace Conference.UnitTests.Application.Presentations;

/// <summary>
/// Starting, filling, completing and cancelling an upload (feature 016, research R5, analysis C1). The store is a fake:
/// these tests check what the handlers ask and what they do with the answer; the real store is tested in
/// InfrastructureTests.
/// </summary>
public class UploadHandlerTests
{
    private FakeCurrentUser currentUser = null!;
    private FakeSpeakerDirectory speakers = null!;
    private FakePresentationStore store = null!;
    private FakePresentationChangedNotifier notifier = null!;
    private readonly SpeakerDto speaker = new(Guid.NewGuid(), "Maria", "Santos");

    [SetUp]
    public void SetUp()
    {
        currentUser = new FakeCurrentUser();
        speakers = new FakeSpeakerDirectory();
        store = new FakePresentationStore();
        notifier = new FakePresentationChangedNotifier();
        speakers.Speakers.Add(speaker);
    }

    private void SignInAs(Guid userId, AccessId level)
    {
        currentUser.SignIn(userId, Guid.NewGuid());
        currentUser.AccessLevel = level;
        currentUser.Name = "Maria Santos";
    }

    private StartPresentationUploadCommandHandler StartHandler() =>
        new(currentUser, speakers, store, new PresentationOptions(), new FixedTimeProvider(), notifier);

    [Test]
    public async Task Speaker_StartsTheirOwnUpload()
    {
        SignInAs(speaker.Id, AccessId.Speaker);

        Result<UploadStartedDto> result = await StartHandler().Handle(new StartPresentationUploadCommand(null, " talk.pdf ", 27), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(store.StartedUpload?.OwnerId, Is.EqualTo(speaker.Id));
            Assert.That(store.StartedUpload?.OwnerName, Is.EqualTo("Maria Santos"));
            Assert.That(store.StartedUpload?.UploadedById, Is.EqualTo(speaker.Id));
            Assert.That(store.StartedUpload?.UploadedByAdmin, Is.False);
            Assert.That(store.StartedUpload?.FileName, Is.EqualTo("talk.pdf"));
            Assert.That(store.StartedUpload?.PageCount, Is.EqualTo(27));
        });
    }

    [Test]
    public async Task Speaker_NamingAnotherSpeaker_IsNotYours_AndNothingIsKept()
    {
        SignInAs(speaker.Id, AccessId.Speaker);

        Result<UploadStartedDto> result = await StartHandler().Handle(new StartPresentationUploadCommand(Guid.NewGuid(), "talk.pdf", 3), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(PresentationErrors.NotYours));
            Assert.That(store.Calls, Is.Empty);
            Assert.That(speakers.Lookups, Is.Zero);
        });
    }

    [Test]
    public async Task Admin_WithoutASpeaker_OrWithAHost_IsSpeakerNotFound()
    {
        SignInAs(Guid.NewGuid(), AccessId.Admin);

        Result<UploadStartedDto> none = await StartHandler().Handle(new StartPresentationUploadCommand(null, "talk.pdf", 3), CancellationToken.None);
        Result<UploadStartedDto> aHost = await StartHandler().Handle(new StartPresentationUploadCommand(Guid.NewGuid(), "talk.pdf", 3), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(none.Error, Is.EqualTo(PresentationErrors.SpeakerNotFound));
            Assert.That(aHost.Error, Is.EqualTo(PresentationErrors.SpeakerNotFound));
            Assert.That(store.Calls, Is.Empty);
        });
    }

    [Test]
    public async Task Admin_UploadsForASpeaker()
    {
        Guid adminId = Guid.NewGuid();
        SignInAs(adminId, AccessId.Admin);

        Result<UploadStartedDto> result = await StartHandler().Handle(new StartPresentationUploadCommand(speaker.Id, "talk.pdf", 3), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(store.StartedUpload?.OwnerId, Is.EqualTo(speaker.Id));
            Assert.That(store.StartedUpload?.OwnerName, Is.EqualTo("Maria Santos"));
            Assert.That(store.StartedUpload?.UploadedById, Is.EqualTo(adminId));
            Assert.That(store.StartedUpload?.UploadedByAdmin, Is.True);
        });
    }

    [Test]
    public async Task Speaker_UploadsWhileIdentityIsAway_ByTheNameInTheirToken()
    {
        speakers.Failure = SpeakerErrors.Unavailable;
        SignInAs(speaker.Id, AccessId.Speaker);
        currentUser.Name = "Maria Santos-Cruz";

        Result<UploadStartedDto> result = await StartHandler().Handle(new StartPresentationUploadCommand(speaker.Id, "talk.pdf", 3), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(store.StartedUpload?.OwnerName, Is.EqualTo("Maria Santos-Cruz"));
            Assert.That(speakers.Lookups, Is.Zero);
        });
    }

    [Test]
    public async Task Admin_WhileIdentityIsAway_IsUnavailable_AndNothingIsKept()
    {
        speakers.Failure = SpeakerErrors.Unavailable;
        SignInAs(Guid.NewGuid(), AccessId.Admin);

        Result<UploadStartedDto> result = await StartHandler().Handle(new StartPresentationUploadCommand(speaker.Id, "talk.pdf", 3), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(SpeakerErrors.Unavailable));
            Assert.That(store.Calls, Is.Empty);
        });
    }

    [Test]
    public async Task Complete_NotifiesOnlyWhenTheStoreSaysSo()
    {
        SignInAs(speaker.Id, AccessId.Speaker);
        CompletePresentationUploadCommandHandler handler = new(currentUser, store, notifier);

        await handler.Handle(new CompletePresentationUploadCommand(Guid.NewGuid()), CancellationToken.None);
        store.CompleteUploadAnswer = FakePresentationStore.Ok(FakePresentationStore.SamplePresentation(), notify: false);
        await handler.Handle(new CompletePresentationUploadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(notifier.Sent, Has.Count.EqualTo(1));
            Assert.That(notifier.Sent[0], Is.EqualTo(FakePresentationStore.Snapshot));
        });
    }

    [Test]
    public async Task AddPage_PassesTheCaller_AndAStoreRefusalComesBackWithoutANotification()
    {
        Guid uploadId = Guid.NewGuid();
        SignInAs(speaker.Id, AccessId.Speaker);
        store.AddPageAnswer = FakePresentationStore.Refused<bool>(PresentationErrors.PageNotPicture);

        Result result = await new AddPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new AddPresentationPageCommand(uploadId, 2, PictureKind.Jpeg, [0xFF, 0xD8, 0xFF]), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(PresentationErrors.PageNotPicture));
            Assert.That(notifier.Sent, Is.Empty);
            Assert.That(store.Calls.Single().Arguments, Is.EqualTo(new object?[] { uploadId, 2, PictureKind.Jpeg, new byte[] { 0xFF, 0xD8, 0xFF }, speaker.Id }));
        });
    }

    [Test]
    public async Task Cancel_PassesTheStoresAnswerThrough()
    {
        SignInAs(speaker.Id, AccessId.Speaker);

        Result result = await new CancelPresentationUploadCommandHandler(currentUser, store, notifier)
            .Handle(new CancelPresentationUploadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(store.Calls.Single().Method, Is.EqualTo(nameof(IPresentationStore.CancelUploadAsync)));
        });
    }

    [TestCase(null, 3, "fileName")]
    [TestCase("   ", 3, "fileName")]
    [TestCase("talk.pdf", null, "pageCount")]
    public async Task StartValidator_RefusesMissingFields(string? fileName, int? pageCount, string field)
    {
        Result<UploadStartedDto> result = await Validate(new StartPresentationUploadCommand(null, fileName, pageCount));

        Assert.Multiple(() =>
        {
            Assert.That(result.Error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(result.Error.FieldErrors?.Keys, Is.EquivalentTo(new[] { field }));
        });
    }

    [Test]
    public async Task StartValidator_RefusesA201CharacterName_AfterTrimming()
    {
        string name = new('a', 201);

        Result<UploadStartedDto> tooLong = await Validate(new StartPresentationUploadCommand(null, name, 3));
        Result<UploadStartedDto> fits = await Validate(new StartPresentationUploadCommand(null, $"  {new string('a', 200)}  ", 3));

        Assert.Multiple(() =>
        {
            Assert.That(tooLong.Error.FieldErrors?.Keys, Is.EquivalentTo(new[] { "fileName" }));
            Assert.That(fits.IsSuccess, Is.True);
        });
    }

    [TestCase(0)]
    [TestCase(201)]
    public async Task StartValidator_RefusesAPageCountOutside1To200_WithItsOwnCode(int pageCount)
    {
        Result<UploadStartedDto> result = await Validate(new StartPresentationUploadCommand(null, "talk.pdf", pageCount));

        Assert.That(result.Error.Code, Is.EqualTo(PresentationErrors.TooManyPages.Code));
    }

    private static Task<Result<UploadStartedDto>> Validate(StartPresentationUploadCommand command)
    {
        ValidationBehavior<StartPresentationUploadCommand, Result<UploadStartedDto>> behavior =
            new([new StartPresentationUploadCommandValidator(new PresentationOptions())]);
        return behavior.Handle(command, _ => Task.FromResult(Result.Success(new UploadStartedDto(Guid.NewGuid()))), CancellationToken.None);
    }
}
