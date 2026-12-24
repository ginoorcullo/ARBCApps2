using Conference.Domain.Common;

namespace Conference.UnitTests.Domain.Common;

public class ErrorTests
{
    [Test]
    public void NewError_DefaultsToValidationType()
    {
        Error error = new("Sample.Failed", "Something failed.");

        Assert.Multiple(() =>
        {
            Assert.That(error.Type, Is.EqualTo(ErrorType.Validation));
            Assert.That(error.FieldErrors, Is.Null);
        });
    }

    [Test]
    public void Validation_KeepsFieldErrorsAndUsesValidationFailedCode()
    {
        Dictionary<string, string[]> fields = new()
        {
            ["email"] = ["Email is required."],
            ["password"] = ["Too short."],
        };

        Error error = Error.Validation(fields);

        Assert.Multiple(() =>
        {
            Assert.That(error.Code, Is.EqualTo("Validation.Failed"));
            Assert.That(error.Type, Is.EqualTo(ErrorType.Validation));
            Assert.That(error.FieldErrors, Is.SameAs(fields));
        });
    }
}
