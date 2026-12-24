using Conference.Domain.Presentations;
using Conference.Domain.References;
using static Conference.UnitTests.Domain.Presentations.PresentationTestData;

namespace Conference.UnitTests.Domain.Presentations;

/// <summary>What's on screen: show, turn, take over, stop, forget (feature 016, FR-009, FR-014).</summary>
public class PresentationScreenTests
{
    private static readonly Guid SpeakerA = Guid.NewGuid();
    private static readonly Guid SpeakerB = Guid.NewGuid();
    private static readonly PresentationCaller CallerA = new(SpeakerA, AccessId.Speaker);
    private static readonly PresentationCaller CallerB = new(SpeakerB, AccessId.Speaker);
    private static readonly PresentationCaller Admin = new(Guid.NewGuid(), AccessId.Admin);

    [Test]
    public void Show_ThenTurn_RaisesTheRevisionEachTime()
    {
        PresentationScreen screen = new();
        Presentation talk = Build(SpeakerA, pageCount: 5);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Show(talk, 2, CallerA).Value, Is.True);
            Assert.That(screen.Revision, Is.EqualTo(1));
            Assert.That(screen.Show(talk, 3, CallerA).Value, Is.True);
            Assert.That(screen.Revision, Is.EqualTo(2));
            Assert.That(screen.Current, Is.EqualTo(new OnScreen(talk.Id, SpeakerA, "Maria Santos", 3, 5)));
        });
    }

    [Test]
    public void Show_TheSamePageAgain_ChangesNothing()
    {
        PresentationScreen screen = new();
        Presentation talk = Build(SpeakerA);
        screen.Show(talk, 2, CallerA);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Show(talk, 2, CallerA).Value, Is.False);
            Assert.That(screen.Revision, Is.EqualTo(1));
        });
    }

    [Test]
    public void Show_AnotherSpeakersPresentation_IsNotYours()
    {
        PresentationScreen screen = new();

        Assert.Multiple(() =>
        {
            Assert.That(screen.Show(Build(SpeakerA), 1, CallerB).Error, Is.EqualTo(PresentationErrors.NotYours));
            Assert.That(screen.Current, Is.Null);
        });
    }

    [Test]
    public void Show_AnAdminShowsAnyone() =>
        Assert.That(new PresentationScreen().Show(Build(SpeakerA), 1, Admin).Value, Is.True);

    [Test]
    public void Show_ASecondSpeakerTakesOver()
    {
        PresentationScreen screen = new();
        screen.Show(Build(SpeakerA), 4, CallerA);
        Presentation talkB = Build(SpeakerB, ownerName: "Ana Cruz");

        Assert.Multiple(() =>
        {
            Assert.That(screen.Show(talkB, 1, CallerB).Value, Is.True);
            Assert.That(screen.Current?.PresentationId, Is.EqualTo(talkB.Id));
            Assert.That(screen.Current?.OwnerName, Is.EqualTo("Ana Cruz"));
        });
    }

    [TestCase(0)]
    [TestCase(4)]
    public void Show_APageOutsideThePresentation_IsOutOfRange(int page) =>
        Assert.That(new PresentationScreen().Show(Build(SpeakerA), page, CallerA).Error, Is.EqualTo(PresentationErrors.PageOutOfRange));

    [Test]
    public void Stop_SomeoneElsesPresentation_IsNotYours()
    {
        PresentationScreen screen = new();
        screen.Show(Build(SpeakerB), 1, CallerB);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Stop(CallerA).Error, Is.EqualTo(PresentationErrors.NotYours));
            Assert.That(screen.Current, Is.Not.Null);
        });
    }

    [Test]
    public void Stop_ByTheOwnerOrAnAdmin_ClearsTheScreen()
    {
        PresentationScreen screen = new();
        screen.Show(Build(SpeakerA), 1, CallerA);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Stop(Admin).Value, Is.True);
            Assert.That(screen.Current, Is.Null);
            Assert.That(screen.Revision, Is.EqualTo(2));
        });
    }

    [Test]
    public void Stop_WithNothingOnScreen_ChangesNothing()
    {
        PresentationScreen screen = new();

        Assert.Multiple(() =>
        {
            Assert.That(screen.Stop(CallerA).Value, Is.False);
            Assert.That(screen.Revision, Is.Zero);
        });
    }

    [Test]
    public void Forget_ClearsOnlyThePresentationOnScreen()
    {
        PresentationScreen screen = new();
        Presentation talk = Build(SpeakerA);
        screen.Show(talk, 1, CallerA);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Forget(Guid.NewGuid()), Is.False);
            Assert.That(screen.Current, Is.Not.Null);
            Assert.That(screen.Forget(talk.Id), Is.True);
            Assert.That(screen.Current, Is.Null);
            Assert.That(screen.Revision, Is.EqualTo(2));
        });
    }

    [Test]
    public void Restore_PutsBackThePage_AtRevisionOne()
    {
        PresentationScreen screen = new();
        OnScreen before = new(Guid.NewGuid(), SpeakerA, "Maria Santos", 3, 5);

        screen.Restore(before);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Current, Is.EqualTo(before));
            Assert.That(screen.Revision, Is.EqualTo(1));
        });
    }

    [Test]
    public void Restore_Nothing_StaysAtRevisionZero()
    {
        PresentationScreen screen = new();

        screen.Restore(null);

        Assert.Multiple(() =>
        {
            Assert.That(screen.Current, Is.Null);
            Assert.That(screen.Revision, Is.Zero);
        });
    }

    [Test]
    public void Restore_Twice_Throws()
    {
        PresentationScreen screen = new();
        screen.Restore(null);

        Assert.That(() => screen.Restore(null), Throws.InvalidOperationException);
    }

    [Test]
    public void Restore_AfterAChange_Throws()
    {
        PresentationScreen screen = new();
        screen.Show(Build(SpeakerA), 1, CallerA);

        Assert.That(() => screen.Restore(null), Throws.InvalidOperationException);
    }

    [Test]
    public void Restore_ThenTurn_CarriesOnFromRevisionOne()
    {
        Presentation talk = Build(SpeakerA, pageCount: 5);
        PresentationScreen screen = new();
        screen.Restore(new OnScreen(talk.Id, SpeakerA, "Maria Santos", 3, 5));

        screen.Show(talk, 4, CallerA);

        Assert.That(screen.Revision, Is.EqualTo(2));
    }

    [Test]
    public void Adopt_AnotherCopysState_RaisesTheRevision_OnlyWhenItDiffers()
    {
        PresentationScreen screen = new();
        Presentation talk = Build(SpeakerA, pageCount: 5);
        screen.Show(talk, 2, CallerA);
        OnScreen elsewhere = new(talk.Id, SpeakerA, "Maria Santos", 5, 5);

        bool adopted = screen.Adopt(elsewhere);
        bool again = screen.Adopt(elsewhere);
        bool cleared = screen.Adopt(null);

        Assert.Multiple(() =>
        {
            Assert.That(adopted, Is.True);
            Assert.That(again, Is.False, "the same state changes nothing");
            Assert.That(cleared, Is.True);
            Assert.That(screen.Current, Is.Null);
            Assert.That(screen.Revision, Is.EqualTo(3));
        });
    }

    [Test]
    public void EachScreen_HasItsOwnInstanceId()
    {
        PresentationScreen first = new();
        PresentationScreen second = new();

        Assert.That(first.InstanceId, Is.Not.EqualTo(second.InstanceId));
    }

    [Test]
    public void CanReadPages_ASpeakerReadsAnotherOnlyWhileItsOnScreen()
    {
        Presentation talkA = Build(SpeakerA);
        OnScreen showingA = new(talkA.Id, SpeakerA, "Maria Santos", 1, 3);

        Assert.Multiple(() =>
        {
            Assert.That(PresentationRules.CanReadPages(talkA, null, CallerB), Is.False);
            Assert.That(PresentationRules.CanReadPages(talkA, showingA, CallerB), Is.True);
            Assert.That(PresentationRules.CanReadPages(talkA, null, CallerA), Is.True);
            Assert.That(PresentationRules.CanReadPages(talkA, null, new PresentationCaller(Guid.NewGuid(), AccessId.Host)), Is.False);
        });
    }
}
