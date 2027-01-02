using Conference.Api.Authentication;
using Conference.Api.Contracts.Presentations;
using Conference.Api.Http;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Application.Presentations.AddPresentationPage;
using Conference.Application.Presentations.CancelPresentationUpload;
using Conference.Application.Presentations.CompletePresentationUpload;
using Conference.Application.Presentations.GetPresentationPage;
using Conference.Application.Presentations.GetPresentationScreen;
using Conference.Application.Presentations.ListPresentations;
using Conference.Application.Presentations.ListSpeakers;
using Conference.Application.Presentations.RemovePresentation;
using Conference.Application.Presentations.StopPresenting;
using Conference.Domain.Presentations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Shared.Api;
using Shared.Domain;

namespace Conference.Api.Controllers;

/// <summary>
/// Uploading and presenting (feature 016, contracts/presentations-api.md). Speakers and Admins only. Presentations and
/// the screen are kept in a private Cloudflare R2 bucket since feature 018, so they survive restarts; never in the
/// database or on the API's disk. Pages are still read through the API, with the same checks on every request (FR-012),
/// and no storage address ever reaches a browser. When the storage can't be reached, actions answer 503
/// <c>Presentation.StorageUnavailable</c>. None of these actions count towards the guests' question limits (FR-022).
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
/// <param name="options">The per-page limit, read for every page upload (analysis U1).</param>
[ApiController]
[Route("api/conference/[controller]")]
[Authorize(Policy = AuthPolicies.SpeakerOrAdmin)]
public class PresentationsController(ISender sender, PresentationOptions options) : ControllerBase
{
    /// <summary>The presentations the caller may see: all for an Admin, their own (0 or 1) for a Speaker.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the presentations, newest first; 401; 403; 503 when the stored presentations haven't loaded within 10 s.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PresentationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<PresentationResponse>>> ListPresentations(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PresentationDto>> result = await sender.Send(new ListPresentationsQuery(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(PresentationResponse.From).ToList()) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Everyone who is a Speaker here, for an Admin's upload on their behalf (feature 017, FR-008). <c>AdminOnly</c> is added to
    /// the class's <c>SpeakerOrAdmin</c>: ASP.NET Core requires every policy on the class and the action to pass, so a
    /// Speaker gets 403 here. The names come from identity.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the Speakers, sorted by last then first name; 401; 403; 503 when identity doesn't answer.</returns>
    [HttpGet("speakers")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [ProducesResponseType(typeof(IReadOnlyList<SpeakerResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<SpeakerResponse>>> ListSpeakers(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<SpeakerDto>> result = await sender.Send(new ListSpeakersQuery(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(SpeakerResponse.From).ToList()) : this.ToProblem(result.Error);
    }

    /// <summary>Starts an upload. A Speaker uploads for themselves; an Admin names the Speaker (FR-008c).</summary>
    /// <param name="request">The Speaker (Admins), the file name and the page count.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the upload's id; 400; 401; 403 for another Speaker's id; 404 when the account isn't a Speaker; 409 when the server is full; 503 when the stored presentations haven't loaded within 10 s, or when an Admin's Speaker can't be looked up because identity doesn't answer.</returns>
    [HttpPost("uploads")]
    [ProducesResponseType(typeof(UploadStartedResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UploadStartedResponse>> StartPresentationUpload(StartUploadRequest request, CancellationToken cancellationToken)
    {
        Result<UploadStartedDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, UploadStartedResponse.From(result.Value))
            : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Adds one prepared page. The body is the picture itself (JPEG, PNG or WebP), read straight into memory, never
    /// through a form, which would write it to the API's disk (research R2), and written to the storage before the 204
    /// (feature 018). Any refusal drops the whole upload.
    /// </summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="pageNumber">The page number, from 1.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 400 for a page that isn't a picture, is too large or out of range; 401; 403; 404 for an unknown upload; 409 when the server is full; 503 when the page couldn't be stored.</returns>
    [HttpPut("uploads/{uploadId:guid}/pages/{pageNumber:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AddPresentationPage(Guid uploadId, int pageNumber, CancellationToken cancellationToken)
    {
        // The limit is the setting, per request (no [RequestSizeLimit], whose value is fixed when compiled): Kestrel then
        // refuses a client that sends more than it declared, while RawBody refuses a declared size above it.
        IHttpMaxRequestBodySizeFeature? bodyLimit = HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false })
        {
            bodyLimit.MaxRequestBodySize = options.MaxBytesPerPage;
        }

        RawBodyResult body = await RawBody.ReadExactAsync(Request, options.MaxBytesPerPage, cancellationToken);
        if (body is not RawBodyResult.Ok ok)
        {
            return this.ToProblem(body is RawBodyResult.TooLarge ? PresentationErrors.PageTooLarge : PresentationErrors.PageNotPicture);
        }

        Result result = await sender.Send(new AddPresentationPageCommand(uploadId, pageNumber, Request.ContentType, ok.Content), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Completes an upload: it replaces the Speaker's earlier presentation (FR-008). The new presentation counts once its
    /// details are written to the storage; until then the earlier one stays (feature 018).
    /// </summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the presentation; 400 when pages are missing; 401; 403; 404 for an unknown upload; 503 when it couldn't be stored (the upload is dropped, the earlier presentation stays).</returns>
    [HttpPost("uploads/{uploadId:guid}/complete")]
    [ProducesResponseType(typeof(PresentationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PresentationResponse>> CompletePresentationUpload(Guid uploadId, CancellationToken cancellationToken)
    {
        Result<PresentationDto> result = await sender.Send(new CompletePresentationUploadCommand(uploadId), cancellationToken);

        return result.IsSuccess ? Ok(PresentationResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Cancels an upload. Always 204, also for an unknown or another user's upload, which stays as it is. Its stored pages
    /// are deleted afterwards, best effort; a failure there is only logged.
    /// </summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 401; 403.</returns>
    [HttpDelete("uploads/{uploadId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CancelPresentationUpload(Guid uploadId, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(new CancelPresentationUploadCommand(uploadId), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>
    /// One page picture, as stored, read from the storage on each request after the access check (FR-012); the bucket is
    /// never exposed. <c>Cache-Control: no-store</c> keeps slides out of disk caches; screens keep the pages they fetched
    /// in memory instead (research R7).
    /// </summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="pageNumber">The page, from 1.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the picture; 400 for a page out of range; 401; 403 for another Speaker's presentation not on screen; 404; 503 when the page couldn't be read from the storage.</returns>
    [HttpGet("{presentationId:guid}/pages/{pageNumber:int}")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPresentationPage(Guid presentationId, int pageNumber, CancellationToken cancellationToken)
    {
        Result<PresentationPageDto> result = await sender.Send(new GetPresentationPageQuery(presentationId, pageNumber), cancellationToken);
        if (result.IsFailure)
        {
            return this.ToProblem(result.Error);
        }

        Response.Headers.CacheControl = "no-store";
        return File(result.Value.Content, result.Value.ContentType);
    }

    /// <summary>Removes a presentation (its Speaker, or an Admin). If it was on screen, the screens go black (FR-009).</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 401; 403 for another Speaker's; 404; 503 when its details couldn't be deleted from the storage (nothing is removed).</returns>
    [HttpDelete("{presentationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RemovePresentation(Guid presentationId, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(new RemovePresentationCommand(presentationId), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>
    /// What the presentation screens show. Never touches the database (FR-021). After a restart it waits (up to 10 s)
    /// for the stored screen to be restored instead of answering "nothing".
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the screen state; 401; 403; 503 when the stored presentations haven't loaded within 10 s.</returns>
    [HttpGet("screen")]
    [ProducesResponseType(typeof(ScreenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ScreenResponse>> GetPresentationScreen(CancellationToken cancellationToken)
    {
        Result<ScreenSnapshot> result = await sender.Send(new GetPresentationScreenQuery(), cancellationToken);

        return result.IsSuccess ? Ok(ScreenResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Starts presenting, turns a page or takes over the screens (FR-014). The new state is saved to the storage in the
    /// background, so a page turn never waits for it (research R5).
    /// </summary>
    /// <param name="request">The presentation and the page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the screen state; 400; 401; 403 for another Speaker's; 404; 503 when the stored presentations haven't loaded within 10 s.</returns>
    [HttpPut("screen")]
    [ProducesResponseType(typeof(ScreenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ScreenResponse>> ShowPresentationPage(ShowPageRequest request, CancellationToken cancellationToken)
    {
        Result<ScreenSnapshot> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Ok(ScreenResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>Stops the presentation on screen. With nothing on screen it changes nothing.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the screen state; 401; 403 when someone else's presentation is on screen; 503 when the stored presentations haven't loaded within 10 s.</returns>
    [HttpDelete("screen")]
    [ProducesResponseType(typeof(ScreenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ScreenResponse>> StopPresenting(CancellationToken cancellationToken)
    {
        Result<ScreenSnapshot> result = await sender.Send(new StopPresentingCommand(), cancellationToken);

        return result.IsSuccess ? Ok(ScreenResponse.From(result.Value)) : this.ToProblem(result.Error);
    }
}
