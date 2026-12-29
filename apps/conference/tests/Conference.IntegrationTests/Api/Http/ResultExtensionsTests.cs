using Conference.Domain.Presentations;
using Microsoft.AspNetCore.Mvc;
using Shared.Api;

namespace Conference.IntegrationTests.Api.Http;

public class ResultExtensionsTests
{
    private sealed class TestController : ControllerBase;

    [Test]
    public void ToProblem_StorageUnavailable_Is503WithItsCode()
    {
        ObjectResult result = new TestController().ToProblem(PresentationErrors.StorageUnavailable);

        ProblemDetails problem = (ProblemDetails)result.Value!;
        Assert.Multiple(() =>
        {
            Assert.That(result.StatusCode, Is.EqualTo(503));
            Assert.That(problem.Status, Is.EqualTo(503));
            Assert.That(problem.Extensions["code"], Is.EqualTo("Presentation.StorageUnavailable"));
        });
    }
}
