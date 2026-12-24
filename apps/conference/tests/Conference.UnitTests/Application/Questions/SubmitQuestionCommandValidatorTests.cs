using Conference.Application.Behaviors;
using Conference.Application.Questions;
using Conference.Application.Questions.SubmitQuestion;
using Conference.Domain.Common;

namespace Conference.UnitTests.Application.Questions;

public class SubmitQuestionCommandValidatorTests
{
    private readonly SubmitQuestionCommandValidator _validator = new();

    // Runs the validator through the pipeline behavior, so the test sees the error the client gets.
    private async Task<Error> PipelineErrorAsync(SubmitQuestionCommand command)
    {
        ValidationBehavior<SubmitQuestionCommand, Result<QuestionDto>> behavior = new([_validator]);

        Result<QuestionDto> result = await behavior.Handle(
            command,
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);
        return result.Error;
    }

    [TestCase("How do I deploy to Render?", "Ana")]
    [TestCase("How do I deploy to Render?", null)]
    [TestCase("How do I deploy to Render?", "   ")]
    public void ValidInput_Passes(string question, string? askedBy) =>
        Assert.That(_validator.Validate(new SubmitQuestionCommand(question, askedBy)).IsValid, Is.True);

    [TestCase("")]
    [TestCase("   ")]
    public async Task BlankQuestion_ReturnsTextRequired(string question)
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand(question, null));

        Assert.That(error.Code, Is.EqualTo("Question.TextRequired"));
    }

    [Test]
    public async Task QuestionLongerThan2000AfterTrimming_ReturnsTextTooLong()
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand(new string('q', 2001), null));

        Assert.That(error.Code, Is.EqualTo("Question.TextTooLong"));
    }

    [Test]
    public void Question2000WithSurroundingSpaces_Passes() =>
        Assert.That(_validator.Validate(new SubmitQuestionCommand($"  {new string('q', 2000)}  ", null)).IsValid, Is.True);

    [Test]
    public async Task AskedByLongerThan50AfterTrimming_ReturnsAskedByTooLong()
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand("Why?", new string('a', 51)));

        Assert.That(error.Code, Is.EqualTo("Question.AskedByTooLong"));
    }

    [Test]
    public void AskedBy50WithSurroundingSpaces_Passes() =>
        Assert.That(_validator.Validate(new SubmitQuestionCommand("Why?", $" {new string('a', 50)} ")).IsValid, Is.True);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Grace Baptist")]
    public void ValidChurch_Passes(string? church) =>
        Assert.That(_validator.Validate(new SubmitQuestionCommand("Why?", null, church)).IsValid, Is.True);

    [Test]
    public void Church60WithSurroundingSpaces_Passes() =>
        Assert.That(_validator.Validate(new SubmitQuestionCommand("Why?", null, $"  {new string('c', 60)}  ")).IsValid, Is.True);

    [Test]
    public async Task ChurchLongerThan60AfterTrimming_ReturnsChurchTooLong()
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand("Why?", null, new string('c', 61)));

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo("Question.ChurchTooLong"));
            Assert.That(error.FieldErrors?.Keys, Is.EquivalentTo(new[] { "church" }));
        });
    }

    [Test]
    public async Task LongNameAndLongChurch_ReturnsValidationFailedListingBoth()
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand("Why?", new string('a', 51), new string('c', 61)));

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(error.FieldErrors?.Keys, Is.EquivalentTo(new[] { "askedBy", "church" }));
        });
    }

    [Test]
    public async Task BothInvalid_ReturnsValidationFailedListingBoth()
    {
        Error error = await PipelineErrorAsync(new SubmitQuestionCommand("", new string('a', 51)));

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(error.FieldErrors?.Keys, Is.EquivalentTo(new[] { "question", "askedBy" }));
        });
    }
}
