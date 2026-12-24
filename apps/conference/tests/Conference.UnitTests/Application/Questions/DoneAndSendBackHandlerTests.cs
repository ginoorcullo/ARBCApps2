using Conference.Application.Questions;
using Conference.Application.Questions.MarkQuestionDone;
using Conference.Application.Questions.SendBackQuestion;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Application.Questions;

public class DoneAndSendBackHandlerTests
{
    private QuestionTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new QuestionTestContext();

    private Task<Result<QuestionDto>> DoneAsync(int id) =>
        new MarkQuestionDoneCommandHandler(_context.Questions, _context.States, _context.UnitOfWork, _context.Notifier)
            .Handle(new MarkQuestionDoneCommand(id), CancellationToken.None);

    private Task<Result<QuestionDto>> SendBackAsync(int id) =>
        new SendBackQuestionCommandHandler(_context.Questions, _context.States, _context.UnitOfWork, _context.Notifier)
            .Handle(new SendBackQuestionCommand(id), CancellationToken.None);

    // ---------- live updates (feature 014) ----------

    [Test]
    public async Task Done_Saved_SignalsTheQueue()
    {
        QuestionPool question = _context.AddQueued();

        await DoneAsync(question.Id);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Queue }));
    }

    [Test]
    public async Task SendBack_Saved_SignalsTheQueue()
    {
        QuestionPool question = _context.AddQueued();

        await SendBackAsync(question.Id);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Queue }));
    }

    [Test]
    public async Task Both_Refused_SignalNothing()
    {
        QuestionPool waiting = _context.AddWaiting();

        await DoneAsync(99);
        await SendBackAsync(99);
        await DoneAsync(waiting.Id);
        await SendBackAsync(waiting.Id);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task Both_FailedSave_SignalNothing()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        await DoneAsync(a.Id);
        await SendBackAsync(b.Id);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task Done_Queued_ReturnsDone_AndSavesOnce()
    {
        QuestionPool question = _context.AddQueued();

        Result<QuestionDto> result = await DoneAsync(question.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("Done"));
            Assert.That(result.Value.Position, Is.Null);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task SendBack_Queued_ReturnsWaiting_AndMovesTheNextUp()
    {
        QuestionPool first = _context.AddQueued("First");
        QuestionPool second = _context.AddQueued("Second");

        Result<QuestionDto> result = await SendBackAsync(first.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Status, Is.EqualTo("Waiting"));
            Assert.That(second.QueueEntries.Single(e => e.IsActive).Priority, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Both_UnknownId_ReturnNotFound()
    {
        Result<QuestionDto> done = await DoneAsync(99);
        Result<QuestionDto> sentBack = await SendBackAsync(99);

        Assert.Multiple(() =>
        {
            Assert.That(done.Error, Is.EqualTo(QuestionErrors.NotFound));
            Assert.That(sentBack.Error, Is.EqualTo(QuestionErrors.NotFound));
        });
    }

    [Test]
    public async Task Both_WaitingQuestion_ReturnNotInQueue_WithoutSaving()
    {
        QuestionPool waiting = _context.AddWaiting();

        Result<QuestionDto> done = await DoneAsync(waiting.Id);
        Result<QuestionDto> sentBack = await SendBackAsync(waiting.Id);

        Assert.Multiple(() =>
        {
            Assert.That(done.Error, Is.EqualTo(QuestionErrors.NotInQueue));
            Assert.That(sentBack.Error, Is.EqualTo(QuestionErrors.NotInQueue));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task Both_SaveConflict_IsPassedThrough()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        Result<QuestionDto> done = await DoneAsync(a.Id);
        Result<QuestionDto> sentBack = await SendBackAsync(b.Id);

        Assert.Multiple(() =>
        {
            Assert.That(done.Error, Is.EqualTo(QuestionErrors.QueueChanged));
            Assert.That(sentBack.Error, Is.EqualTo(QuestionErrors.QueueChanged));
        });
    }
}
