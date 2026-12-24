using Conference.Application.Behaviors;
using Conference.Application.Presentations;
using Conference.Application.Presentations.GetPresentationPage;
using Conference.Application.Presentations.GetPresentationScreen;
using Conference.Application.Presentations.ListPresentations;
using Conference.Application.Presentations.RemovePresentation;
using Conference.Application.Presentations.ShowPresentationPage;
using Conference.Application.Presentations.StopPresenting;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Presentations;

/// <summary>Showing, stopping, removing and reading (feature 016, FR-014, FR-021, analysis C1).</summary>
public class ScreenHandlerTests
{
    private static readonly Guid SpeakerId = Guid.NewGuid();

    private FakeCurrentUser currentUser = null!;
    private FakePresentationStore store = null!;
    private FakePresentationChangedNotifier notifier = null!;

    [SetUp]
    public void SetUp()
    {
        currentUser = new FakeCurrentUser();
        currentUser.SignIn(SpeakerId, Guid.NewGuid());
        currentUser.AccessLevel = AccessId.Speaker;
        store = new FakePresentationStore();
        notifier = new FakePresentationChangedNotifier();
    }

    [Test]
    public async Task Show_PassesTheCaller_AndNotifiesWhenTheScreenChanged()
    {
        Guid presentationId = Guid.NewGuid();

        Result<ScreenSnapshot> result = await new ShowPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new ShowPresentationPageCommand(presentationId, 4), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FakePresentationStore.Snapshot));
            Assert.That(store.Calls.Single().Arguments, Is.EqualTo(new object?[] { presentationId, 4 }));
            Assert.That(store.Calls.Single().Caller, Is.EqualTo(new PresentationCaller(SpeakerId, AccessId.Speaker)));
            Assert.That(notifier.Sent, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Show_TheSamePageAgain_SendsNothing()
    {
        store.ShowAnswer = FakePresentationStore.Ok(FakePresentationStore.Snapshot, notify: false);

        await new ShowPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new ShowPresentationPageCommand(Guid.NewGuid(), 4), CancellationToken.None);

        Assert.That(notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task Show_AnotherSpeakersPresentation_IsForbidden_WithoutANotification()
    {
        store.ShowAnswer = FakePresentationStore.Refused<ScreenSnapshot>(PresentationErrors.NotYours);

        Result<ScreenSnapshot> result = await new ShowPresentationPageCommandHandler(currentUser, store, notifier)
            .Handle(new ShowPresentationPageCommand(Guid.NewGuid(), 1), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error.Code, Is.EqualTo("Presentation.NotYours"));
            Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Forbidden));
            Assert.That(notifier.Sent, Is.Empty);
        });
    }

    [Test]
    public async Task Stop_And_Remove_NotifyOnlyWhenTheStoreSaysSo()
    {
        store.StopAnswer = FakePresentationStore.Ok(FakePresentationStore.Snapshot, notify: false);
        await new StopPresentingCommandHandler(currentUser, store, notifier).Handle(new StopPresentingCommand(), CancellationToken.None);
        Assert.That(notifier.Sent, Is.Empty, "nothing was on screen");

        ScreenSnapshot cleared = FakePresentationStore.Snapshot with { Revision = 9 };
        store.RemoveAnswer = new(Result.Success(true), cleared, Notify: true);
        Result removed = await new RemovePresentationCommandHandler(currentUser, store, notifier)
            .Handle(new RemovePresentationCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(removed.IsSuccess, Is.True);
            Assert.That(notifier.Sent.Single(), Is.EqualTo(cleared));
            Assert.That(notifier.Sent.Single().Current, Is.Null);
        });
    }

    [Test]
    public async Task Queries_NeverNotify_EvenWhenTheStoreSweptSomething()
    {
        store.ListAnswer = FakePresentationStore.Ok<IReadOnlyList<PresentationDto>>([], notify: true);
        store.GetScreenAnswer = FakePresentationStore.Ok(FakePresentationStore.Snapshot, notify: true);
        store.GetPageAnswer = FakePresentationStore.Ok(new PresentationPageDto(PictureKind.Jpeg, [1]), notify: true);

        await new ListPresentationsQueryHandler(currentUser, store).Handle(new ListPresentationsQuery(), CancellationToken.None);
        await new GetPresentationScreenQueryHandler(store).Handle(new GetPresentationScreenQuery(), CancellationToken.None);
        Result<PresentationPageDto> page = await new GetPresentationPageQueryHandler(currentUser, store)
            .Handle(new GetPresentationPageQuery(Guid.NewGuid(), 1), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(page.Value.Content, Is.EqualTo(new byte[] { 1 }));
            Assert.That(notifier.Sent, Is.Empty);
        });
    }

    [TestCase(null, 1, "presentationId")]
    [TestCase("8f9c6a4e-2b6f-4f1e-9a3d-1c2b3d4e5f60", null, "pageNumber")]
    [TestCase("8f9c6a4e-2b6f-4f1e-9a3d-1c2b3d4e5f60", 0, "pageNumber")]
    public async Task ShowValidator_RefusesAMissingOrZeroField(string? presentationId, int? pageNumber, string field)
    {
        ValidationBehavior<ShowPresentationPageCommand, Result<ScreenSnapshot>> behavior = new([new ShowPresentationPageCommandValidator()]);
        ShowPresentationPageCommand command = new(presentationId is null ? null : Guid.Parse(presentationId), pageNumber);

        Result<ScreenSnapshot> result = await behavior.Handle(
            command,
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(result.Error.FieldErrors?.Keys, Is.EquivalentTo(new[] { field }));
        });
    }
}
