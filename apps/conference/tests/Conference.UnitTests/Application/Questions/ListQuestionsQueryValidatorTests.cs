using Conference.Application.Behaviors;
using Conference.Application.Questions;
using Conference.Application.Questions.ListQuestions;
using Conference.Domain.Common;

namespace Conference.UnitTests.Application.Questions;

public class ListQuestionsQueryValidatorTests
{
    private readonly ListQuestionsQueryValidator _validator = new();

    [TestCase(null)]
    [TestCase("Waiting")]
    [TestCase("inqueue")]
    [TestCase("DONE")]
    [TestCase("Rejected")]
    public void KnownStatusOrNone_Passes(string? status) =>
        Assert.That(_validator.Validate(new ListQuestionsQuery(status)).IsValid, Is.True);

    // Numbers are refused on purpose: Enum.TryParse would accept "3" or "99" (research R10).
    [TestCase("3")]
    [TestCase("99")]
    [TestCase("Foo")]
    [TestCase("")]
    [TestCase("In Queue")]
    public async Task UnknownStatus_ReturnsInvalidStatus(string status)
    {
        ValidationBehavior<ListQuestionsQuery, Result<IReadOnlyList<QuestionDto>>> behavior = new([_validator]);

        Result<IReadOnlyList<QuestionDto>> result = await behavior.Handle(
            new ListQuestionsQuery(status),
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);

        Assert.That(result.Error.Code, Is.EqualTo("Question.InvalidStatus"));
    }
}
