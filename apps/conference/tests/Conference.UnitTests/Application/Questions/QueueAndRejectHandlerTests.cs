using Conference.Application.Abstractions;
using Conference.Application.Questions;
using Conference.Application.Questions.QueueQuestion;
using Conference.Application.Questions.RejectQuestion;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Questions;

public class QueueAndRejectHandlerTests
{
    private QuestionTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new QuestionTestContext();

    private QueueQuestionCommandHandler QueueHandler() =>
        new(_context.Questions, _context.States, _context.UnitOfWork, _context.QueueOptions, _context.Notifier);

    // A Host by default, so the existing cases keep their meaning; the Co-Host cases pass their own level (feature 015).
    private RejectQuestionCommandHandler RejectHandler(AccessId? caller = AccessId.Host) =>
        new(_context.Questions, _context.States, _context.UnitOfWork, _context.Notifier, new FakeCurrentUser { AccessLevel = caller });

    // ---------- live updates (feature 014) ----------

    [Test]
    public async Task Queue_Saved_SignalsTheQueue()
    {
        QuestionPool waiting = _context.AddWaiting();

        await QueueHandler().Handle(new QueueQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Queue }));
    }

    [Test]
    public async Task Queue_RefusedOrFailedSave_SignalsNothing()
    {
        await QueueHandler().Handle(new QueueQuestionCommand(99), CancellationToken.None);
        QuestionPool waiting = _context.AddWaiting();
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;
        await QueueHandler().Handle(new QueueQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task Reject_Queued_SignalsTheQueue()
    {
        QuestionPool queued = _context.AddQueued();

        await RejectHandler().Handle(new RejectQuestionCommand(queued.Id), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Queue }));
    }

    [Test]
    public async Task Reject_Waiting_SignalsThePoolOnly()
    {
        QuestionPool waiting = _context.AddWaiting();

        await RejectHandler().Handle(new RejectQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Pool }));
    }

    [Test]
    public async Task Reject_RefusedOrFailedSave_SignalsNothing()
    {
        QuestionPool closed = _context.AddWaiting();
        closed.Reject();
        await RejectHandler().Handle(new RejectQuestionCommand(closed.Id), CancellationToken.None);
        await RejectHandler().Handle(new RejectQuestionCommand(99), CancellationToken.None);
        QuestionPool waiting = _context.AddWaiting();
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;
        await RejectHandler().Handle(new RejectQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    // ---------- queue ----------

    [Test]
    public async Task Queue_UnknownId_ReturnsNotFound()
    {
        Result<QuestionDto> result = await QueueHandler().Handle(new QueueQuestionCommand(99), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.NotFound));
    }

    [Test]
    public async Task Queue_Waiting_GoesToTheEnd_AndSavesOnce()
    {
        _context.AddQueued("First");
        _context.AddQueued("Second");
        QuestionPool waiting = _context.AddWaiting("Third");

        Result<QuestionDto> result = await QueueHandler().Handle(new QueueQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("InQueue"));
            Assert.That(result.Value.Position, Is.EqualTo(3));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.States.State.Version, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Queue_UsesTheConfiguredLimit()
    {
        QueueQuestionCommandHandler handler = new(
            _context.Questions, _context.States, _context.UnitOfWork, new QueueOptions { MaxActiveEntries = 1 }, _context.Notifier);
        _context.AddQueued("Fills the queue of one");
        QuestionPool waiting = _context.AddWaiting();

        Result<QuestionDto> result = await handler.Handle(new QueueQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueFull));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task Queue_SaveConflict_IsPassedThrough()
    {
        QuestionPool waiting = _context.AddWaiting();
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        Result<QuestionDto> result = await QueueHandler().Handle(new QueueQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
    }

    // ---------- reject ----------

    [Test]
    public async Task Reject_Waiting_DoesNotTouchTheQueue()
    {
        QuestionPool waiting = _context.AddWaiting();

        Result<QuestionDto> result = await RejectHandler().Handle(new RejectQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("Rejected"));
            Assert.That(_context.States.Loaded, Is.False);
            Assert.That(_context.Questions.QueuedLoaded, Is.False);
            Assert.That(_context.States.State.Version, Is.Zero);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Reject_Queued_GoesThroughQueueState_AndMovesTheOthersUp()
    {
        QuestionPool first = _context.AddQueued("First");
        QuestionPool second = _context.AddQueued("Second");
        int versionBefore = _context.States.State.Version;

        Result<QuestionDto> result = await RejectHandler().Handle(new RejectQuestionCommand(first.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("Rejected"));
            Assert.That(second.QueueEntries.Single(e => e.IsActive).Priority, Is.EqualTo(1));
            Assert.That(_context.States.State.Version, Is.EqualTo(versionBefore + 1));
        });
    }

    [Test]
    public async Task Reject_AlreadyClosed_ReturnsAlreadyClosed()
    {
        QuestionPool question = _context.AddWaiting();
        question.Reject();

        Result<QuestionDto> result = await RejectHandler().Handle(new RejectQuestionCommand(question.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(QuestionErrors.AlreadyClosed));
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Rejected));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task Reject_UnknownId_ReturnsNotFound()
    {
        Result<QuestionDto> result = await RejectHandler().Handle(new RejectQuestionCommand(99), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.NotFound));
    }

    // ---------- who may reject (feature 015, research R4) ----------

    [Test]
    public async Task Reject_Waiting_ByCoHost_IsSaved()
    {
        QuestionPool waiting = _context.AddWaiting();

        Result<QuestionDto> result = await RejectHandler(AccessId.CoHost).Handle(new RejectQuestionCommand(waiting.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("Rejected"));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Pool }));
        });
    }

    [TestCase(AccessId.CoHost)]
    [TestCase(AccessId.Speaker)]
    [TestCase(null)]
    public async Task Reject_Queued_ByNonQueueManager_IsRefused_AndChangesNothing(AccessId? caller)
    {
        QuestionPool first = _context.AddQueued("First");
        QuestionPool second = _context.AddQueued("Second");
        int versionBefore = _context.States.State.Version;

        Result<QuestionDto> result = await RejectHandler(caller).Handle(new RejectQuestionCommand(first.Id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChangeNotAllowed));
            Assert.That(first.QuestionStatusId, Is.EqualTo(QuestionStatusId.InQueue));
            Assert.That(second.QueueEntries.Single(e => e.IsActive).Priority, Is.EqualTo(2));
            Assert.That(_context.States.State.Version, Is.EqualTo(versionBefore));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.Notifier.Sent, Is.Empty);
        });
    }

    [TestCase(AccessId.Host)]
    [TestCase(AccessId.Admin)]
    public async Task Reject_Queued_ByQueueManager_IsSaved(AccessId caller)
    {
        QuestionPool queued = _context.AddQueued();

        Result<QuestionDto> result = await RejectHandler(caller).Handle(new RejectQuestionCommand(queued.Id), CancellationToken.None);

        Assert.That(result.Value.Status, Is.EqualTo("Rejected"));
    }

    [Test]
    public async Task Reject_UnknownId_ByCoHost_IsStillNotFound()
    {
        Result<QuestionDto> result = await RejectHandler(AccessId.CoHost).Handle(new RejectQuestionCommand(99), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.NotFound));
    }

    [Test]
    public async Task Reject_Closed_ByCoHost_IsStillAlreadyClosed()
    {
        QuestionPool question = _context.AddWaiting();
        question.Reject();

        Result<QuestionDto> result = await RejectHandler(AccessId.CoHost).Handle(new RejectQuestionCommand(question.Id), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.AlreadyClosed));
    }
}
