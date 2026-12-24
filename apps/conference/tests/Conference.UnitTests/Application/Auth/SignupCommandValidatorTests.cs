using Conference.Application.Auth;
using Conference.Application.Auth.Signup;
using Conference.Application.Behaviors;
using Conference.Domain.Common;
using FluentValidation;
using FluentValidation.Results;

namespace Conference.UnitTests.Application.Auth;

public class SignupCommandValidatorTests
{
    private readonly SignupCommandValidator _validator = new();

    private static SignupCommand Valid() => new("Ben", "Cruz", "ben@example.com", "ben", "correct horse battery", "Host");

    private string[] InvalidFields(SignupCommand command)
    {
        ValidationResult result = _validator.Validate(command);
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }

    // Runs the validator through the pipeline behavior, so the test sees the error code the client gets.
    private async Task<Error> PipelineErrorAsync(SignupCommand command)
    {
        ValidationBehavior<SignupCommand, Result<UserProfileDto>> behavior = new([_validator]);

        Result<UserProfileDto> result = await behavior.Handle(
            command,
            _ => throw new AssertionException("The handler must not run for invalid input."),
            CancellationToken.None);
        return result.Error;
    }

    [Test]
    public void ValidInput_Passes()
    {
        Assert.That(_validator.Validate(Valid()).IsValid, Is.True);
    }

    [Test]
    public void ThreeProblems_AreAllReportedAtOnce()
    {
        SignupCommand command = Valid() with { FirstName = " ", Email = "no-at-sign", Password = "short" };

        Assert.That(InvalidFields(command), Is.EquivalentTo(new[] { "FirstName", "Email", "Password" }));
    }

    [Test]
    public void NamesAndUsername_AreAtMost50Characters()
    {
        string tooLong = new('x', 51);
        SignupCommand command = Valid() with { FirstName = tooLong, LastName = tooLong, Username = tooLong };

        Assert.That(InvalidFields(command), Is.EquivalentTo(new[] { "FirstName", "LastName", "Username" }));
    }

    [Test]
    public void EmailOver254Characters_IsRefused()
    {
        string email = new string('e', 250) + "@x.io";

        Assert.That(InvalidFields(Valid() with { Email = email }), Is.EqualTo(new[] { "Email" }));
    }

    // Guest never; "Co-Host" is the display name, not the API name; numbers never pick a level (not even Speaker's 5).
    [TestCase("Guest")]
    [TestCase("Owner")]
    [TestCase("1")]
    [TestCase("3")]
    [TestCase("")]
    [TestCase("Co-Host")]
    [TestCase("4")]
    [TestCase("5")]
    public async Task AccessLevelAlone_IsAccessLevelNotAllowed(string accessLevel)
    {
        Error error = await PipelineErrorAsync(Valid() with { AccessLevel = accessLevel });

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo("Auth.AccessLevelNotAllowed"));
            Assert.That(error.FieldErrors!.Keys, Is.EquivalentTo(new[] { "accessLevel" }));
            Assert.That(error.FieldErrors!["accessLevel"], Is.EqualTo(new[] { "The access level must be Speaker, Co-Host, Host or Admin." }));
        });
    }

    [Test]
    public async Task AccessLevelWithAnotherProblem_IsValidationFailedListingBoth()
    {
        Error error = await PipelineErrorAsync(Valid() with { AccessLevel = "Guest", FirstName = "" });

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(error.FieldErrors!.Keys, Is.EquivalentTo(new[] { "accessLevel", "firstName" }));
        });
    }

    [TestCase("Host")]
    [TestCase("host")]
    [TestCase("Admin")]
    [TestCase("ADMIN")]
    [TestCase("CoHost")]
    [TestCase("cohost")]
    [TestCase("COHOST")]
    [TestCase("Speaker")]
    [TestCase("speaker")]
    public void SpeakerCoHostHostAndAdmin_PassIgnoringCase(string accessLevel)
    {
        Assert.That(_validator.Validate(Valid() with { AccessLevel = accessLevel }).IsValid, Is.True);
    }
}
