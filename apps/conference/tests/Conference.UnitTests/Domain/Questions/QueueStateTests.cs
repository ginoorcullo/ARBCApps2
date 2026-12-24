using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.UnitTests.Domain.TestDoubles;

namespace Conference.UnitTests.Domain.Questions;

/// <summary>The queue rules on <see cref="QueueState"/> (data-model.md; research R5).</summary>
public class QueueStateTests
{
    private const int Limit = 10;

    private int _nextId;

    [SetUp]
    public void SetUp() => _nextId = 1;

    private QuestionPool NewQuestion() => TestIds.Assign(QuestionPool.Create($"Question {_nextId}?", null).Value, _nextId++);

    private static int? Position(QuestionPool question) => question.QueueEntries.SingleOrDefault(e => e.IsActive)?.Priority;

    // Queues each question in order, keeping `queued` as the caller would load it: In Queue, by position.
    private static List<QuestionPool> QueueAll(QueueState state, params QuestionPool[] questions)
    {
        List<QuestionPool> queued = [];
        foreach (QuestionPool question in questions)
        {
            Assert.That(state.Enqueue(question, queued, Limit).IsSuccess, Is.True);
            queued.Add(question);
        }

        return queued;
    }

    private static void AssertFails(Result result, Error expected) => Assert.That(result.Error, Is.EqualTo(expected));

    // ---------- US3: enqueue ----------

    [Test]
    public void CreateInitial_IsVersionZero_DisplayOff()
    {
        QueueState state = QueueState.CreateInitial();

        Assert.Multiple(() =>
        {
            Assert.That(state.Id, Is.EqualTo(QueueState.SingletonId));
            Assert.That(state.Version, Is.Zero);
            Assert.That(state.IsDisplayLive, Is.False);
        });
    }

    [Test]
    public void Enqueue_PutsQuestionsAtTheEnd_InOrder_AndRaisesVersionEachTime()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();

        QueueAll(state, a, b, c);

        Assert.Multiple(() =>
        {
            Assert.That(Position(a), Is.EqualTo(1));
            Assert.That(Position(b), Is.EqualTo(2));
            Assert.That(Position(c), Is.EqualTo(3));
            Assert.That(c.QuestionStatusId, Is.EqualTo(QuestionStatusId.InQueue));
            Assert.That(state.Version, Is.EqualTo(3));
        });
    }

    [Test]
    public void Enqueue_WhenFull_FailsWithQueueFull_AndChangesNothing()
    {
        QueueState state = QueueState.CreateInitial();
        List<QuestionPool> queued = QueueAll(state, Enumerable.Range(0, Limit).Select(_ => NewQuestion()).ToArray());
        QuestionPool extra = NewQuestion();

        Result result = state.Enqueue(extra, queued, Limit);

        Assert.Multiple(() =>
        {
            AssertFails(result, QuestionErrors.QueueFull);
            Assert.That(extra.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(state.Version, Is.EqualTo(Limit));
        });
    }

    [Test]
    public void Enqueue_QuestionNotWaiting_FailsWithNotWaiting_AndKeepsVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a);

        Result result = state.Enqueue(a, queued, Limit);

        Assert.Multiple(() =>
        {
            AssertFails(result, QuestionErrors.NotWaiting);
            Assert.That(state.Version, Is.EqualTo(1));
        });
    }

    // ---------- US3: reject a queued question ----------

    [Test]
    public void Reject_FirstOfThree_RejectsIt_MovesTheOthersUp_AndRaisesVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c);

        Result result = state.Reject(a, queued);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(a.QuestionStatusId, Is.EqualTo(QuestionStatusId.Rejected));
            Assert.That(Position(a), Is.Null);
            Assert.That(Position(b), Is.EqualTo(1));
            Assert.That(Position(c), Is.EqualTo(2));
            Assert.That(state.Version, Is.EqualTo(4));
        });
    }

    [Test]
    public void Reject_Middle_KeepsTheOthersInOrder()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c);

        state.Reject(b, queued);

        Assert.Multiple(() =>
        {
            Assert.That(Position(a), Is.EqualTo(1));
            Assert.That(Position(c), Is.EqualTo(2));
        });
    }

    [Test]
    public void Reject_QuestionNotInQueue_FailsWithNotInQueue_AndChangesNothing()
    {
        // QueueState.Reject is only for queued questions; a Waiting one is rejected with question.Reject() directly.
        QueueState state = QueueState.CreateInitial();
        QuestionPool waiting = NewQuestion();

        Result result = state.Reject(waiting, []);

        Assert.Multiple(() =>
        {
            AssertFails(result, QuestionErrors.NotInQueue);
            Assert.That(waiting.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(state.Version, Is.Zero);
        });
    }

    [Test]
    public void Reject_ClosedQuestion_FailsWithNotInQueue()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool rejected = NewQuestion();
        rejected.Reject();

        AssertFails(state.Reject(rejected, []), QuestionErrors.NotInQueue);
    }

    // ---------- US4: done and send back ----------

    [Test]
    public void MarkDone_FirstOfThree_MovesTheOthersUp_AndRaisesVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c);

        Result result = state.MarkDone(a, queued);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(a.QuestionStatusId, Is.EqualTo(QuestionStatusId.Done));
            Assert.That(Position(b), Is.EqualTo(1));
            Assert.That(Position(c), Is.EqualTo(2));
            Assert.That(state.Version, Is.EqualTo(4));
        });
    }

    [Test]
    public void SendBack_LastOfThree_KeepsTheOthers_AndReturnsItToWaiting()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c);

        Result result = state.SendBack(c, queued);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(c.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
            Assert.That(Position(a), Is.EqualTo(1));
            Assert.That(Position(b), Is.EqualTo(2));
            Assert.That(state.Version, Is.EqualTo(4));
        });
    }

    [Test]
    public void MarkDone_InAFullQueue_FreesAPlace()
    {
        QueueState state = QueueState.CreateInitial();
        List<QuestionPool> queued = QueueAll(state, Enumerable.Range(0, Limit).Select(_ => NewQuestion()).ToArray());
        QuestionPool first = queued[0];
        state.MarkDone(first, queued);
        queued.Remove(first);
        QuestionPool extra = NewQuestion();

        Result result = state.Enqueue(extra, queued, Limit);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(Position(extra), Is.EqualTo(Limit));
        });
    }

    // ---------- US6: reorder ----------

    private static int[] Ids(params QuestionPool[] questions) => questions.Select(q => q.Id).ToArray();

    [Test]
    public void Reorder_DToFront_SetsPositions_AndRaisesVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion(), d = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c, d);

        Result result = state.Reorder(Ids(d, a, b, c), 4, queued);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(new[] { Position(d), Position(a), Position(b), Position(c) }, Is.EqualTo(new int?[] { 1, 2, 3, 4 }));
            Assert.That(state.Version, Is.EqualTo(5));
        });
    }

    [Test]
    public void Reorder_SameOrder_SucceedsWithoutChangingVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b);

        Result result = state.Reorder(Ids(a, b), 2, queued);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(state.Version, Is.EqualTo(2));
        });
    }

    [Test]
    public void Reorder_StaleVersion_IsCheckedFirst_EvenWhenTheIdsAreWrongToo()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b);

        Result result = state.Reorder([999], 1, queued);

        Assert.Multiple(() =>
        {
            AssertFails(result, QuestionErrors.QueueChanged);
            Assert.That(Position(a), Is.EqualTo(1));
        });
    }

    [TestCase("missing")]
    [TestCase("extra")]
    [TestCase("duplicate")]
    public void Reorder_NotExactlyTheQueuedQuestions_FailsWithInvalidOrder(string problem)
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c);
        int[] order = problem switch
        {
            "missing" => Ids(c, a),
            "extra" => [.. Ids(c, a, b), 999],
            _ => Ids(c, c, a),
        };

        Result result = state.Reorder(order, 3, queued);

        Assert.Multiple(() =>
        {
            AssertFails(result, QuestionErrors.InvalidOrder);
            Assert.That(state.Version, Is.EqualTo(3));
        });
    }

    [Test]
    public void Reorder_WhileLive_OnScreenQuestionMustStayFirst()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion(), c = NewQuestion(), d = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b, c, d);
        state.GoLive();

        Result moveFirst = state.Reorder(Ids(b, a, c, d), 4, queued);
        Result keepFirst = state.Reorder(Ids(a, d, b, c), 4, queued);

        Assert.Multiple(() =>
        {
            AssertFails(moveFirst, QuestionErrors.OnAirMustStayFirst);
            Assert.That(keepFirst.IsSuccess, Is.True);
            Assert.That(new[] { Position(a), Position(d), Position(b), Position(c) }, Is.EqualTo(new int?[] { 1, 2, 3, 4 }));
            Assert.That(state.Current(queued), Is.SameAs(a));
        });
    }

    [Test]
    public void Reorder_WhileOff_TheFirstQuestionCanMove()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b);

        Assert.That(state.Reorder(Ids(b, a), 2, queued).IsSuccess, Is.True);
    }

    [Test]
    public void Reorder_EmptyQueue_WithTheRightVersion_Succeeds() =>
        Assert.That(QueueState.CreateInitial().Reorder([], 0, []).IsSuccess, Is.True);

    // ---------- US5: display switch ----------

    [Test]
    public void GoLiveAndGoOff_SetTheSwitch_TwiceIsFine_AndNeverChangeVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QueueAll(state, NewQuestion());

        state.GoLive();
        state.GoLive();
        bool liveAfterTwice = state.IsDisplayLive;
        state.GoOff();
        state.GoOff();

        Assert.Multiple(() =>
        {
            Assert.That(liveAfterTwice, Is.True);
            Assert.That(state.IsDisplayLive, Is.False);
            Assert.That(state.Version, Is.EqualTo(1), "only the enqueue counted");
        });
    }

    [Test]
    public void Current_IsNull_WhenOff_OrQueueEmpty_AndPositionOne_WhenLive()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool a = NewQuestion(), b = NewQuestion();
        List<QuestionPool> queued = QueueAll(state, a, b);

        QuestionPool? whenOff = state.Current(queued);
        state.GoLive();
        QuestionPool? whenLive = state.Current(queued);
        QuestionPool? whenEmpty = state.Current([]);

        Assert.Multiple(() =>
        {
            Assert.That(whenOff, Is.Null);
            Assert.That(whenLive, Is.SameAs(a));
            Assert.That(whenEmpty, Is.Null);
        });
    }

    [Test]
    public void MarkDoneOrSendBack_WaitingQuestion_FailsWithNotInQueue_AndKeepsVersion()
    {
        QueueState state = QueueState.CreateInitial();
        QuestionPool waiting = NewQuestion();

        Assert.Multiple(() =>
        {
            AssertFails(state.MarkDone(waiting, []), QuestionErrors.NotInQueue);
            AssertFails(state.SendBack(waiting, []), QuestionErrors.NotInQueue);
            Assert.That(state.Version, Is.Zero);
        });
    }
}
