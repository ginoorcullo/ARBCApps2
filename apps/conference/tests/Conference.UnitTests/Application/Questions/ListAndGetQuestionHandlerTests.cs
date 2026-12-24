using Conference.Application.Questions;
using Conference.Application.Questions.GetQuestion;
using Conference.Application.Questions.ListQuestions;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Questions;

public class ListAndGetQuestionHandlerTests
{
    private FakeQuestionQueries _queries = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _queries = new FakeQuestionQueries();

    private static QuestionDto Dto(int id, string status = "Waiting") =>
        new(id, $"Question {id}?", null, null, status, new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc), null);

    [Test]
    public async Task List_WithoutStatus_AsksForTheDefaultList()
    {
        _queries.List.Add(Dto(1));

        Result<IReadOnlyList<QuestionDto>> result =
            await new ListQuestionsQueryHandler(_queries).Handle(new ListQuestionsQuery(null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_queries.ListCalled, Is.True);
            Assert.That(_queries.LastStatus, Is.Null);
            Assert.That(result.Value, Has.Count.EqualTo(1));
        });
    }

    [TestCase("rejected", QuestionStatusId.Rejected)]
    [TestCase("InQueue", QuestionStatusId.InQueue)]
    public async Task List_WithStatus_PassesTheParsedStatus(string status, QuestionStatusId expected)
    {
        await new ListQuestionsQueryHandler(_queries).Handle(new ListQuestionsQuery(status), CancellationToken.None);

        Assert.That(_queries.LastStatus, Is.EqualTo(expected));
    }

    [Test]
    public async Task Get_KnownId_ReturnsTheQuestion()
    {
        _queries.ById[7] = Dto(7, "Rejected");

        Result<QuestionDto> result = await new GetQuestionQueryHandler(_queries).Handle(new GetQuestionQuery(7), CancellationToken.None);

        Assert.That(result.Value.Id, Is.EqualTo(7));
    }

    [Test]
    public async Task Get_UnknownId_ReturnsNotFound()
    {
        Result<QuestionDto> result = await new GetQuestionQueryHandler(_queries).Handle(new GetQuestionQuery(99), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.NotFound));
    }
}
