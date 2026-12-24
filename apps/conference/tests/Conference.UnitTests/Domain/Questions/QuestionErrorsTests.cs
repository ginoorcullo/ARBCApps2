using Conference.Domain.Common;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Domain.Questions;

/// <summary>
/// Codes, kinds and messages of the question and queue errors (data-model.md, Error codes). The kind decides the
/// HTTP status, so a status conflict (409) can be told apart from bad input (400).
/// </summary>
public class QuestionErrorsTests
{
    private static IEnumerable<TestCaseData> Errors()
    {
        yield return Case(QuestionErrors.TextRequired, "Question.TextRequired", ErrorType.Validation);
        yield return Case(QuestionErrors.TextTooLong, "Question.TextTooLong", ErrorType.Validation);
        yield return Case(QuestionErrors.AskedByTooLong, "Question.AskedByTooLong", ErrorType.Validation);
        yield return Case(QuestionErrors.ChurchTooLong, "Question.ChurchTooLong", ErrorType.Validation);
        yield return Case(QuestionErrors.NotWaiting, "Question.NotWaiting", ErrorType.Conflict);
        yield return Case(QuestionErrors.NotInQueue, "Question.NotInQueue", ErrorType.Conflict);
        yield return Case(QuestionErrors.AlreadyClosed, "Question.AlreadyClosed", ErrorType.Conflict);
        yield return Case(QuestionErrors.InvalidPriority, "Queue.InvalidPriority", ErrorType.Validation);
        yield return Case(QuestionErrors.QueueFull, "Queue.Full", ErrorType.Conflict);
        yield return Case(QuestionErrors.QueueChangeNotAllowed, "Queue.ChangeNotAllowed", ErrorType.Forbidden);
        yield return Case(QuestionErrors.NotFound, "Question.NotFound", ErrorType.NotFound);
        yield return Case(QuestionErrors.ChangedByOthers, "Question.ChangedByOthers", ErrorType.Conflict);
        yield return Case(QuestionErrors.InvalidStatus, "Question.InvalidStatus", ErrorType.Validation);
        yield return Case(QuestionErrors.QueueChanged, "Queue.Changed", ErrorType.Conflict);
        yield return Case(QuestionErrors.InvalidOrder, "Queue.InvalidOrder", ErrorType.Validation);
        yield return Case(QuestionErrors.OnAirMustStayFirst, "Queue.OnAirMustStayFirst", ErrorType.Conflict);
    }

    private static TestCaseData Case(Error error, string code, ErrorType type) =>
        new TestCaseData(error, code, type).SetArgDisplayNames(code);

    [TestCaseSource(nameof(Errors))]
    public void Error_HasItsCodeAndType(Error error, string code, ErrorType type)
    {
        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo(code));
            Assert.That(error.Type, Is.EqualTo(type));
            Assert.That(error.Message, Is.Not.Empty);
        });
    }

    [Test]
    public void NotInQueue_CoversDoneAndSendBack() =>
        Assert.That(QuestionErrors.NotInQueue.Message, Is.EqualTo("Only a queued question can be marked done or sent back."));

    [Test]
    public void NewErrors_HaveTheContractMessages()
    {
        Assert.Multiple(() =>
        {
            Assert.That(QuestionErrors.NotFound.Message, Is.EqualTo("The question doesn't exist."));
            Assert.That(QuestionErrors.ChangedByOthers.Message, Is.EqualTo("The question was changed by someone else. Reload and try again."));
            Assert.That(QuestionErrors.InvalidStatus.Message, Is.EqualTo("Status must be Waiting, InQueue, Done or Rejected."));
            Assert.That(QuestionErrors.QueueChanged.Message, Is.EqualTo("The queue has changed. Reload and try again."));
            Assert.That(QuestionErrors.InvalidOrder.Message, Is.EqualTo("The order must list every queued question exactly once."));
            Assert.That(QuestionErrors.OnAirMustStayFirst.Message, Is.EqualTo("The question on screen must stay first while the display is live."));
            Assert.That(QuestionErrors.ChurchTooLong.Message, Is.EqualTo("Church must be at most 60 characters."));
            Assert.That(QuestionErrors.QueueChangeNotAllowed.Message, Is.EqualTo("Only a Host or Admin can change the queue."));
        });
    }
}
