using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.AddPresentationPage;

/// <summary>One prepared page of an upload (feature 016, FR-023).</summary>
/// <param name="UploadId">The upload.</param>
/// <param name="PageNumber">The page number, from 1.</param>
/// <param name="ContentType">The declared content type.</param>
/// <param name="Content">The picture's bytes, read straight from the request body (research R2).</param>
public sealed record AddPresentationPageCommand(Guid UploadId, int? PageNumber, string? ContentType, byte[] Content) : IRequest<Result>;
