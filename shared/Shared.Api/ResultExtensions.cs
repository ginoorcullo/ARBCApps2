using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Domain;

namespace Shared.Api;

/// <summary>
/// Turns a failed <see cref="Result"/> into an HTTP problem response, so every endpoint answers failures the same
/// way: RFC 9457 problem details with a stable <c>code</c>.
/// </summary>
public static class ResultExtensions
{
    /// <summary>The problem-details extension that carries <see cref="Error.Code"/>.</summary>
    public const string CodeExtension = "code";

    /// <summary>
    /// Maps an error to a problem response. The status comes from <see cref="Error.Type"/>; an error with
    /// <see cref="Error.FieldErrors"/> becomes a validation problem listing every field.
    /// </summary>
    /// <param name="controller">The controller answering the request.</param>
    /// <param name="error">The failure to report.</param>
    /// <returns>A problem response with status, title, detail and <c>code</c>.</returns>
    public static ObjectResult ToProblem(this ControllerBase controller, Error error)
    {
        int status = StatusCodeFor(error.Type);

        ProblemDetails problem = error.FieldErrors is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(error.FieldErrors.ToDictionary(pair => pair.Key, pair => pair.Value));

        problem.Status = status;
        problem.Title = error.Code;
        problem.Detail = error.Message;
        problem.Extensions[CodeExtension] = error.Code;

        string? traceId = controller.HttpContext?.TraceIdentifier;
        if (traceId is not null)
        {
            problem.Extensions["traceId"] = traceId;
        }

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>The HTTP status for an error type.</summary>
    /// <param name="type">The error type.</param>
    /// <returns>400, 401, 403, 404, 409, 429 or 503.</returns>
    public static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
