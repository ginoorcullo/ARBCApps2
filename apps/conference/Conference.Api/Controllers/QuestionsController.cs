using Conference.Api.Authentication;
using Conference.Api.Contracts.Questions;
using Conference.Api.Http;
using Conference.Api.RateLimiting;
using Conference.Application.Questions;
using Conference.Application.Questions.GetQuestion;
using Conference.Application.Questions.GetQueue;
using Conference.Application.Questions.ListQuestions;
using Conference.Application.Questions.MarkQuestionDone;
using Conference.Application.Questions.QueueQuestion;
using Conference.Application.Questions.RejectQuestion;
using Conference.Application.Questions.SendBackQuestion;
using Conference.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Conference.Api.Controllers;

/// <summary>
/// Conference question operations (contracts/questions-api.md). Each action binds the request, sends one command or
/// query through MediatR, and maps the <see cref="Result"/> to a response.
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
[ApiController]
[Route("api/conference/[controller]")]
public class QuestionsController(ISender sender) : ControllerBase
{
    /// <summary>Submits a new question. Anyone may submit, signed in or not.</summary>
    /// <param name="request">The question text and an optional asker name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 201 with the new question and its location; 400 for invalid input; 429 when the guest or the network sent too
    /// many questions in a short time.
    /// </returns>
    [AllowAnonymous]
    [LimitGuestSubmissions]
    [HttpPost]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<QuestionResponse>> SubmitQuestion(SubmitQuestionRequest request, CancellationToken cancellationToken)
    {
        Result<QuestionDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetQuestion), new { id = result.Value.Id }, QuestionResponse.From(result.Value))
            : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Lists questions: by default Waiting, In Queue and Done (not Rejected). In Queue come first by position, then
    /// Waiting and Done by submission time. Co-Hosts, Hosts and Admins.
    /// </summary>
    /// <param name="status">Only this status: <c>Waiting</c>, <c>InQueue</c>, <c>Done</c> or <c>Rejected</c>, ignoring case.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the questions; 400 for an unknown status; 401 when not signed in; 403 without Co-Host, Host or Admin.</returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<QuestionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<QuestionResponse>>> ListQuestions([FromQuery] string? status, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<QuestionDto>> result = await sender.Send(new ListQuestionsQuery(status), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(QuestionResponse.From).ToList()) : this.ToProblem(result.Error);
    }

    /// <summary>Gets one question, in any status. Co-Hosts, Hosts and Admins.</summary>
    /// <param name="id">The question id. Not a whole number → no route match → 404.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the question; 401 when not signed in; 403 without Co-Host, Host or Admin; 404 when unknown.</returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponse>> GetQuestion(int id, CancellationToken cancellationToken)
    {
        Result<QuestionDto> result = await sender.Send(new GetQuestionQuery(id), cancellationToken);

        return result.IsSuccess ? Ok(QuestionResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>Puts a Waiting question at the end of the answering queue. Co-Hosts, Hosts and Admins.</summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the queued question; 401; 403; 404 when unknown; 409 when it isn't Waiting, the queue is full, or the
    /// queue changed at the same moment.
    /// </returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpPost("{id:int}/queue")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ActionResult<QuestionResponse>> QueueQuestion(int id, CancellationToken cancellationToken) =>
        SendAsync(new QueueQuestionCommand(id), cancellationToken);

    /// <summary>
    /// Rejects a Waiting or queued question; the questions behind a queued one move up. Co-Hosts may reject a Waiting
    /// question only; a queued one needs a Host or Admin (feature 015).
    /// </summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the rejected question; 401; 403 without Co-Host, Host or Admin, or for a Co-Host rejecting a queued
    /// question (<c>Queue.ChangeNotAllowed</c>); 404 when unknown; 409 when already Done or Rejected, or changed at the
    /// same moment.
    /// </returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpPost("{id:int}/reject")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ActionResult<QuestionResponse>> RejectQuestion(int id, CancellationToken cancellationToken) =>
        SendAsync(new RejectQuestionCommand(id), cancellationToken);

    /// <summary>Marks a queued question answered; the questions behind it move up. Hosts and Admins only.</summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the Done question; 401; 403; 404 when unknown; 409 when it isn't In Queue, or the queue changed at the same moment.</returns>
    [Authorize(Policy = AuthPolicies.HostOrAdmin)]
    [HttpPost("{id:int}/done")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ActionResult<QuestionResponse>> MarkQuestionDone(int id, CancellationToken cancellationToken) =>
        SendAsync(new MarkQuestionDoneCommand(id), cancellationToken);

    /// <summary>Sends a queued question back to Waiting; the questions behind it move up. Hosts and Admins only.</summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the Waiting question; 401; 403; 404 when unknown; 409 when it isn't In Queue, or the queue changed at the same moment.</returns>
    [Authorize(Policy = AuthPolicies.HostOrAdmin)]
    [HttpPost("{id:int}/send-back")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ActionResult<QuestionResponse>> SendBackQuestion(int id, CancellationToken cancellationToken) =>
        SendAsync(new SendBackQuestionCommand(id), cancellationToken);

    /// <summary>The answering queue with its version, for reordering. Co-Hosts (read only), Hosts and Admins.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the queue; 401; 403.</returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpGet("queue")]
    [ProducesResponseType(typeof(QueueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<QueueResponse>> GetQueue(CancellationToken cancellationToken)
    {
        Result<QueueDto> result = await sender.Send(new GetQueueQuery(), cancellationToken);

        return result.IsSuccess ? Ok(QueueResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Saves a full new queue order, all or nothing. Refused when the queue changed since the given version, when the
    /// ids aren't exactly the queued questions, or when it would move the on-screen question. Hosts and Admins only.
    /// </summary>
    /// <param name="request">The version the order is based on, and every queued question id in the new order.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the saved queue and its new version; 400 for a missing field or ids that aren't the queue;
    /// 401; 403; 409 for a stale version or the on-screen rule.
    /// </returns>
    [Authorize(Policy = AuthPolicies.HostOrAdmin)]
    [HttpPut("queue/order")]
    [ProducesResponseType(typeof(QueueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QueueResponse>> SaveQueueOrder(SaveQueueOrderRequest request, CancellationToken cancellationToken)
    {
        Result<QueueDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Ok(QueueResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    // The status-change actions all send one command and answer 200 with the changed question.
    private async Task<ActionResult<QuestionResponse>> SendAsync(IRequest<Result<QuestionDto>> command, CancellationToken cancellationToken)
    {
        Result<QuestionDto> result = await sender.Send(command, cancellationToken);

        return result.IsSuccess ? Ok(QuestionResponse.From(result.Value)) : this.ToProblem(result.Error);
    }
}
