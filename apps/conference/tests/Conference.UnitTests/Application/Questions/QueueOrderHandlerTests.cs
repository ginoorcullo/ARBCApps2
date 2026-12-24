using Conference.Application.Abstractions;
using Conference.Application.Behaviors;
using Conference.Application.Questions;
using Conference.Application.Questions.GetQueue;
using Conference.Application.Questions.SaveQueueOrder;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Application.Questions;

public class QueueOrderHandlerTests
{
    private QuestionTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new QuestionTestContext();

    private SaveQueueOrderCommandHandler SaveHandler() =>
        new(_context.Questions, _context.States, _context.UnitOfWork, _context.Queries, _context.QueueOptions, _context.Notifier);

    // ---------- live updates (feature 014) ----------

    [Test]
    public async Task Save_Saved_SignalsTheQueue()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");

        await SaveHandler().Handle(new SaveQueueOrderCommand(_context.States.State.Version, [b.Id, a.Id]), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Queue }));
    }

    [Test]
    public async Task Save_StaleVersionOrFailedSave_SignalsNothing()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");
        await SaveHandler().Handle(new SaveQueueOrderCommand(99, [b.Id, a.Id]), CancellationToken.None);
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;
        await SaveHandler().Handle(new SaveQueueOrderCommand(_context.States.State.Version, [b.Id, a.Id]), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    private static int? Position(QuestionPool question) => question.QueueEntries.Single(e => e.IsActive).Priority;

    private static async Task<Error> PipelineErrorAsync(SaveQueueOrderCommand command)
    {
        ValidationBehavior<SaveQueueOrderCommand, Result<QueueDto>> behavior = new([new SaveQueueOrderCommandValidator()]);

        Result<QueueDto> result = await behavior.Handle(
            command,
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);
        return result.Error;
    }

    [Test]
    public async Task GetQueue_ReportsTheConfiguredLimit()
    {
        GetQueueQueryHandler handler = new(_context.Queries, new QueueOptions { MaxActiveEntries = 7 });

        Result<QueueDto> result = await handler.Handle(new GetQueueQuery(), CancellationToken.None);

        Assert.That(result.Value.MaxActive, Is.EqualTo(7));
    }

    [Test]
    public async Task Save_ValidOrder_Reorders_SavesOnce_AndReturnsTheQueueRead()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");
        _context.Queries.Queue = (3, false);

        Result<QueueDto> result = await SaveHandler().Handle(
            new SaveQueueOrderCommand(_context.States.State.Version, [b.Id, a.Id]), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(Position(b), Is.EqualTo(1));
            Assert.That(Position(a), Is.EqualTo(2));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(result.Value.Version, Is.EqualTo(3), "the response is read back through the queries");
        });
    }

    [Test]
    public async Task Save_StaleVersion_ReturnsQueueChanged_WithoutSaving()
    {
        QuestionPool a = _context.AddQueued("A");

        Result<QueueDto> result = await SaveHandler().Handle(new SaveQueueOrderCommand(99, [a.Id]), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task Save_ConflictOnSave_IsPassedThrough()
    {
        QuestionPool a = _context.AddQueued("A");
        QuestionPool b = _context.AddQueued("B");
        _context.UnitOfWork.FailWith = QuestionErrors.QueueChanged;

        Result<QueueDto> result = await SaveHandler().Handle(
            new SaveQueueOrderCommand(_context.States.State.Version, [b.Id, a.Id]), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
    }

    [Test]
    public async Task Validator_MissingVersion_Fails() =>
        Assert.That((await PipelineErrorAsync(new SaveQueueOrderCommand(null, []))).Code, Is.EqualTo(Error.ValidationFailedCode));

    [Test]
    public async Task Validator_NegativeVersion_Fails() =>
        Assert.That((await PipelineErrorAsync(new SaveQueueOrderCommand(-1, []))).Code, Is.EqualTo(Error.ValidationFailedCode));

    [Test]
    public async Task Validator_MissingIds_Fails() =>
        Assert.That((await PipelineErrorAsync(new SaveQueueOrderCommand(0, null))).Code, Is.EqualTo(Error.ValidationFailedCode));

    [Test]
    public async Task Validator_DuplicateIds_ReturnsInvalidOrder() =>
        Assert.That((await PipelineErrorAsync(new SaveQueueOrderCommand(0, [1, 1]))).Code, Is.EqualTo("Queue.InvalidOrder"));
}
