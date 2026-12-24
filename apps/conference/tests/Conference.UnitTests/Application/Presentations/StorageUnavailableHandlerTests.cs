using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Application.Presentations.AddPresentationPage;
using Conference.Application.Presentations.CancelPresentationUpload;
using Conference.Application.Presentations.CompletePresentationUpload;
using Conference.Application.Presentations.GetPresentationPage;
using Conference.Application.Presentations.GetPresentationScreen;
using Conference.Application.Presentations.ListPresentations;
using Conference.Application.Presentations.RemovePresentation;
using Conference.Application.Presentations.ShowPresentationPage;
using Conference.Application.Presentations.StartPresentationUpload;
using Conference.Application.Presentations.StopPresenting;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Presentations;

/// <summary>
/// Every presentation handler passes the store's <c>Presentation.StorageUnavailable</c> through unchanged, sends no
/// notification for it, and hands its cancellation token to the store (feature 018, research R3).
/// </summary>
public class StorageUnavailableHandlerTests
{
    private FakeCurrentUser currentUser = null!;
    private FakeUserRepository userRepository = null!;
    private FakePresentationStore store = null!;
    private FakePresentationChangedNotifier notifier = null!;
    private CancellationTokenSource cancellation = null!;
    private User speaker = null!;

    [SetUp]
    public void SetUp()
    {
        currentUser = new FakeCurrentUser();
        userRepository = new FakeUserRepository();
        store = new FakePresentationStore();
        notifier = new FakePresentationChangedNotifier();
        cancellation = new CancellationTokenSource();
        speaker = User.Create("Maria", "Santos", "maria@example.com", "maria", AccessId.Speaker, "hash").Value;
        userRepository.Users.Add(speaker);
        currentUser.SignIn(speaker.Id, Guid.NewGuid());
        currentUser.AccessLevel = AccessId.Speaker;
        store.RefuseEverything(PresentationErrors.StorageUnavailable);
    }

    [TearDown]
    public void TearDown() => cancellation.Dispose();

    private CancellationToken Token => cancellation.Token;

    private void AssertPassedThrough(Error error)
    {
        Assert.Multiple(() =>
        {
            Assert.That(error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(error.Type, Is.EqualTo(ErrorType.Unavailable));
            Assert.That(notifier.Sent, Is.Empty, "a refusal never notifies");
            Assert.That(store.Calls.Single().Token, Is.EqualTo(Token), "the handler's token reaches the store");
        });
    }

    [Test]
    public async Task StartUpload()
    {
        StartPresentationUploadCommandHandler handler = new(
            currentUser, new FakeUserQueries(userRepository), store, new PresentationOptions(), new FixedTimeProvider(), notifier);

        Result<UploadStartedDto> result = await handler.Handle(new StartPresentationUploadCommand(null, "talk.pdf", 3), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task AddPage()
    {
        Result result = await new AddPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new AddPresentationPageCommand(Guid.NewGuid(), 1, PictureKind.Jpeg, [0xFF, 0xD8, 0xFF]), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task CompleteUpload()
    {
        Result<PresentationDto> result = await new CompletePresentationUploadCommandHandler(currentUser, store, notifier)
            .Handle(new CompletePresentationUploadCommand(Guid.NewGuid()), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task CancelUpload()
    {
        // The real store never answers this for a cancel; the handler still passes through whatever it gets.
        Result result = await new CancelPresentationUploadCommandHandler(currentUser, store, notifier)
            .Handle(new CancelPresentationUploadCommand(Guid.NewGuid()), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task Remove()
    {
        Result result = await new RemovePresentationCommandHandler(currentUser, store, notifier)
            .Handle(new RemovePresentationCommand(Guid.NewGuid()), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task List()
    {
        Result<IReadOnlyList<PresentationDto>> result = await new ListPresentationsQueryHandler(currentUser, store)
            .Handle(new ListPresentationsQuery(), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task GetPage()
    {
        Result<PresentationPageDto> result = await new GetPresentationPageQueryHandler(currentUser, store)
            .Handle(new GetPresentationPageQuery(Guid.NewGuid(), 1), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task Show()
    {
        Result<ScreenSnapshot> result = await new ShowPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new ShowPresentationPageCommand(Guid.NewGuid(), 1), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task Stop()
    {
        Result<ScreenSnapshot> result = await new StopPresentingCommandHandler(currentUser, store, notifier)
            .Handle(new StopPresentingCommand(), Token);

        AssertPassedThrough(result.Error);
    }

    [Test]
    public async Task GetScreen()
    {
        Result<ScreenSnapshot> result = await new GetPresentationScreenQueryHandler(store)
            .Handle(new GetPresentationScreenQuery(), Token);

        AssertPassedThrough(result.Error);
    }
}
