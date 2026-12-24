using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Domain.Questions;

/// <summary>User Story 5: queueing questions and moving them through their statuses.</summary>
public class QuestionPoolQueueTests
{
    private const int Limit = 10;

    private static QuestionPool NewQuestion() => QuestionPool.Create("How do I deploy to Render?", "Ana").Value;

    private static QuestionPool Queued()
    {
        QuestionPool question = NewQuestion();
        question.Enqueue(priority: 1, activeCount: 0, maxActive: Limit);
        return question;
    }

    [Test]
    public void Enqueue_FromWaiting_AddsOneActiveEntry()
    {
        QuestionPool question = NewQuestion();

        Result result = question.Enqueue(priority: 1, activeCount: 0, maxActive: Limit);

        QuestionQueue entry = question.QueueEntries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.InQueue));
            Assert.That(entry.IsActive, Is.True);
            Assert.That(entry.Priority, Is.EqualTo(1));
        });
    }

    [Test]
    public void MarkDone_DeactivatesEntryAndClearsPriority()
    {
        QuestionPool question = Queued();

        Result result = question.MarkDone();

        QuestionQueue entry = question.QueueEntries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Done));
            Assert.That(entry.IsActive, Is.False);
            Assert.That(entry.Priority, Is.Null);
        });
    }

    [Test]
    public void Enqueue_WhenQueueIsFull_FailsAndStaysWaiting()
    {
        QuestionPool question = NewQuestion();

        Result result = question.Enqueue(priority: 1, activeCount: Limit, maxActive: Limit);

        AssertFails(result, "Queue.Full");
        Assert.Multiple(() =>
        {
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(question.QueueEntries, Is.Empty);
        });
    }

    [Test]
    public void Enqueue_Twice_Fails() => AssertFails(Queued().Enqueue(2, 1, Limit), "Question.NotWaiting");

    [TestCase(0)]
    [TestCase(-1)]
    public void Enqueue_PriorityBelowOne_Fails(int priority) =>
        AssertFails(NewQuestion().Enqueue(priority, 0, Limit), "Queue.InvalidPriority");

    [Test]
    public void MarkDone_WhenWaiting_Fails() => AssertFails(NewQuestion().MarkDone(), "Question.NotInQueue");

    [Test]
    public void Reject_WhenWaiting_RejectsWithNoEntries()
    {
        QuestionPool question = NewQuestion();

        Result result = question.Reject();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Rejected));
            Assert.That(question.QueueEntries, Is.Empty);
        });
    }

    [Test]
    public void Reject_WhenInQueue_DeactivatesEntry()
    {
        QuestionPool question = Queued();

        Result result = question.Reject();

        QuestionQueue entry = question.QueueEntries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Rejected));
            Assert.That(entry.IsActive, Is.False);
            Assert.That(entry.Priority, Is.Null);
        });
    }

    [Test]
    public void ClosedQuestion_CannotBeRejectedOrMarkedDone()
    {
        QuestionPool done = Queued();
        done.MarkDone();
        QuestionPool rejected = NewQuestion();
        rejected.Reject();

        AssertFails(done.Reject(), "Question.AlreadyClosed");
        AssertFails(rejected.Reject(), "Question.AlreadyClosed");
        AssertFails(done.MarkDone(), "Question.NotInQueue");
        AssertFails(rejected.MarkDone(), "Question.NotInQueue");
    }

    [Test]
    public void Enqueue_WhenRejected_Fails()
    {
        QuestionPool question = NewQuestion();
        question.Reject();

        AssertFails(question.Enqueue(1, 0, Limit), "Question.NotWaiting");
    }

    // ---------- feature 005, US4: send back ----------

    [Test]
    public void SendBack_FromInQueue_ReturnsToWaiting_AndKeepsTheEntryAsHistory()
    {
        QuestionPool question = Queued();

        Result result = question.SendBack();

        QuestionQueue entry = question.QueueEntries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(entry.IsActive, Is.False);
            Assert.That(entry.Priority, Is.Null);
        });
    }

    [Test]
    public void SendBack_ThenEnqueue_HasTwoEntries_OneActive()
    {
        QuestionPool question = Queued();
        question.SendBack();

        Result result = question.Enqueue(1, 0, Limit);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(question.QueueEntries, Has.Count.EqualTo(2));
            Assert.That(question.QueueEntries.Count(e => e.IsActive), Is.EqualTo(1));
        });
    }

    [Test]
    public void SendBack_WhenNotInQueue_Fails()
    {
        QuestionPool waiting = NewQuestion();
        QuestionPool done = Queued();
        done.MarkDone();
        QuestionPool rejected = NewQuestion();
        rejected.Reject();

        AssertFails(waiting.SendBack(), "Question.NotInQueue");
        AssertFails(done.SendBack(), "Question.NotInQueue");
        AssertFails(rejected.SendBack(), "Question.NotInQueue");
    }

    private static void AssertFails(Result result, string code)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        });
    }
}
