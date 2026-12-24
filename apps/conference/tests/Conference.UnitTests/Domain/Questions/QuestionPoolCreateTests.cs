using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Domain.Questions;

/// <summary>User Story 4: submitting a question to the pool.</summary>
public class QuestionPoolCreateTests
{
    [Test]
    public void Create_TrimsAndStartsAsWaiting()
    {
        QuestionPool question = QuestionPool.Create("  How do I deploy to Render?  ", " Ana ").Value;

        Assert.Multiple(() =>
        {
            Assert.That(question.Question, Is.EqualTo("How do I deploy to Render?"));
            Assert.That(question.AskedBy, Is.EqualTo("Ana"));
            Assert.That(question.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void Create_WithoutAsker_IsAnonymous(string? askedBy)
    {
        QuestionPool question = QuestionPool.Create("Why PostgreSQL?", askedBy).Value;

        Assert.That(question.AskedBy, Is.Null);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Create_BlankText_Fails(string text) => AssertFails(QuestionPool.Create(text, null), "Question.TextRequired");

    [Test]
    public void Create_TextOf2001_Fails() => AssertFails(QuestionPool.Create(new string('q', 2001), null), "Question.TextTooLong");

    [Test]
    public void Create_TextOf2000_IsAccepted() => Assert.That(QuestionPool.Create(new string('q', 2000), null).IsSuccess, Is.True);

    [Test]
    public void Create_AskerOf51_Fails() => AssertFails(QuestionPool.Create("Why?", new string('a', 51)), "Question.AskedByTooLong");

    [Test]
    public void Create_TrimsTheChurch() =>
        Assert.That(QuestionPool.Create("Why?", "Ana", "  Grace Baptist  ").Value.OtherDetails.Church, Is.EqualTo("Grace Baptist"));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_BlankChurch_IsNone(string? church) =>
        Assert.That(QuestionPool.Create("Why?", "Ana", church).Value.OtherDetails.Church, Is.Null);

    [Test]
    public void Create_ChurchOf60_IsAccepted() =>
        Assert.That(QuestionPool.Create("Why?", null, new string('c', 60)).Value.OtherDetails.Church, Has.Length.EqualTo(60));

    [Test]
    public void Create_ChurchOf60WithSurroundingSpaces_IsAccepted() =>
        Assert.That(QuestionPool.Create("Why?", null, $"  {new string('c', 60)}  ").IsSuccess, Is.True);

    [Test]
    public void Create_ChurchOf61_Fails() => AssertFails(QuestionPool.Create("Why?", null, new string('c', 61)), "Question.ChurchTooLong");

    [Test]
    public void Create_ChurchWithoutName_KeepsTheChurchAndStaysAnonymous()
    {
        QuestionPool question = QuestionPool.Create("Why?", null, "ARBC").Value;

        Assert.Multiple(() =>
        {
            Assert.That(question.AskedBy, Is.Null);
            Assert.That(question.OtherDetails.Church, Is.EqualTo("ARBC"));
        });
    }

    // The checks run in order (text, name, church), so the first problem wins, as before feature 013.
    [Test]
    public void Create_LongNameAndLongChurch_ReportsTheName() =>
        AssertFails(QuestionPool.Create("Why?", new string('a', 51), new string('c', 61)), "Question.AskedByTooLong");

    [Test]
    public void Create_WithoutChurch_HasNoDetails() =>
        Assert.That(QuestionPool.Create("Why?", "Ana").Value.OtherDetails, Is.EqualTo(QuestionDetails.None));

    private static void AssertFails(Result result, string code)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        });
    }
}
