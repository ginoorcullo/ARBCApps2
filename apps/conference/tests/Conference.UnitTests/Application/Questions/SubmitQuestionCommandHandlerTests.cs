using Conference.Application.Questions;
using Conference.Application.Questions.SubmitQuestion;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Questions;

public class SubmitQuestionCommandHandlerTests
{
    // NUnit reuses one instance for every test in the class, so the fakes are recreated before each test.
    private QuestionTestContext _context = null!; // Assigned in SetUp before every test.
    private FakeQuestionRepository _questions = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new QuestionTestContext();
        _questions = new FakeQuestionRepository();
    }

    private SubmitQuestionCommandHandler Handler() => new(_questions, _context.UnitOfWork, _context.Notifier);

    // ---------- live updates (feature 014) ----------

    [Test]
    public async Task Stored_SignalsThePool()
    {
        await Handler().Handle(new SubmitQuestionCommand("Why?", null), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.EqualTo(new[] { QuestionsChange.Pool }));
    }

    [Test]
    public async Task RefusedByTheDomainOrFailedSave_SignalsNothing()
    {
        await Handler().Handle(new SubmitQuestionCommand(new string('x', QuestionPool.MaxQuestionLength + 1), null), CancellationToken.None);
        _context.UnitOfWork.FailWith = new Error("Test.SaveFailed", "Save failed.");
        await Handler().Handle(new SubmitQuestionCommand("Why?", null), CancellationToken.None);

        Assert.That(_context.Notifier.Sent, Is.Empty);
    }

    [Test]
    public async Task ValidQuestion_StoresOneWaitingQuestion_TrimmedAndSavedOnce()
    {
        Result<QuestionDto> result = await Handler().Handle(new SubmitQuestionCommand("  What is CQRS?  ", "  Ben "), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        QuestionPool stored = _questions.Added.Single();
        Assert.Multiple(() =>
        {
            Assert.That(stored.Question, Is.EqualTo("What is CQRS?"));
            Assert.That(stored.AskedBy, Is.EqualTo("Ben"));
            Assert.That(stored.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task BlankName_IsStoredAsAnonymous()
    {
        await Handler().Handle(new SubmitQuestionCommand("Why?", "   "), CancellationToken.None);

        Assert.That(_questions.Added.Single().AskedBy, Is.Null);
    }

    [Test]
    public async Task Church_IsStoredTrimmed()
    {
        await Handler().Handle(new SubmitQuestionCommand("Why?", null, "  Grace Baptist "), CancellationToken.None);

        Assert.That(_questions.Added.Single().OtherDetails.Church, Is.EqualTo("Grace Baptist"));
    }

    [Test]
    public async Task Success_ReturnsWaitingDtoWithNoPosition()
    {
        Result<QuestionDto> result = await Handler().Handle(new SubmitQuestionCommand("Why?", "Ana"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Id, Is.EqualTo(_questions.Added.Single().Id));
            Assert.That(result.Value.Status, Is.EqualTo("Waiting"));
            Assert.That(result.Value.AskedBy, Is.EqualTo("Ana"));
            Assert.That(result.Value.Position, Is.Null);
        });
    }

    [Test]
    public async Task SaveFailure_IsReturnedUnchanged()
    {
        Error failure = new("Test.SaveFailed", "Save failed.");
        _context.UnitOfWork.FailWith = failure;

        Result<QuestionDto> result = await Handler().Handle(new SubmitQuestionCommand("Why?", null), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(failure));
    }
}
