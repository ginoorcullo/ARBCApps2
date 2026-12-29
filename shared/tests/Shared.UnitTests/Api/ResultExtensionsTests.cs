using Microsoft.AspNetCore.Mvc;
using Shared.Api;
using Shared.Domain;

namespace Shared.UnitTests.Api;

public class ResultExtensionsTests
{
    private sealed class TestController : ControllerBase;

    [TestCase(ErrorType.Validation, 400)]
    [TestCase(ErrorType.Unauthorized, 401)]
    [TestCase(ErrorType.Forbidden, 403)]
    [TestCase(ErrorType.NotFound, 404)]
    [TestCase(ErrorType.Conflict, 409)]
    [TestCase(ErrorType.TooManyRequests, 429)]
    [TestCase(ErrorType.Unavailable, 503)]
    public void ToProblem_MapsTypeToStatusAndCarriesCode(ErrorType type, int expectedStatus)
    {
        Error error = new("Sample.Code", "Sample message.", type);

        ObjectResult result = new TestController().ToProblem(error);

        ProblemDetails problem = (ProblemDetails)result.Value!;
        Assert.Multiple(() =>
        {
            Assert.That(result.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(problem.Status, Is.EqualTo(expectedStatus));
            Assert.That(problem.Detail, Is.EqualTo("Sample message."));
            Assert.That(problem.Extensions["code"], Is.EqualTo("Sample.Code"));
            Assert.That(problem, Is.Not.InstanceOf<ValidationProblemDetails>());
        });
    }

    [Test]
    public void ToProblem_WithFieldErrors_ListsEveryField()
    {
        Error error = Error.Validation(new Dictionary<string, string[]>
        {
            ["email"] = ["Email is required."],
            ["password"] = ["Too short."],
        });

        ObjectResult result = new TestController().ToProblem(error);

        ValidationProblemDetails problem = (ValidationProblemDetails)result.Value!;
        Assert.Multiple(() =>
        {
            Assert.That(result.StatusCode, Is.EqualTo(400));
            Assert.That(problem.Errors.Keys, Is.EquivalentTo(new[] { "email", "password" }));
            Assert.That(problem.Extensions["code"], Is.EqualTo("Validation.Failed"));
        });
    }
}
