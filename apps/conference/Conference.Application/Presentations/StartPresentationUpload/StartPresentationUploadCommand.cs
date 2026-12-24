using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.StartPresentationUpload;

/// <summary>
/// A Speaker, or an Admin on a Speaker's behalf, starts uploading a prepared presentation (feature 016, FR-008c,
/// research R2). The pages follow one by one while the device keeps preparing.
/// </summary>
/// <param name="SpeakerId">The Speaker it's for: required for an Admin; missing or the caller's own id for a Speaker.</param>
/// <param name="FileName">The original file's name, shown only.</param>
/// <param name="PageCount">How many pages will follow.</param>
public sealed record StartPresentationUploadCommand(Guid? SpeakerId, string? FileName, int? PageCount) : IRequest<Result<UploadStartedDto>>;
