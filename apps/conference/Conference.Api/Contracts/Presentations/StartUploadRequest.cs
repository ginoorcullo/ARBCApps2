using Conference.Application.Presentations.StartPresentationUpload;

namespace Conference.Api.Contracts.Presentations;

/// <summary>Body of <c>POST /api/conference/presentations/uploads</c> (feature 016).</summary>
/// <param name="SpeakerId">The Speaker it's for: required for an Admin; missing or the caller's own id for a Speaker.</param>
/// <param name="FileName">The original file's name, at most 200 characters after trimming.</param>
/// <param name="PageCount">How many pages will follow: 1 to 200.</param>
/// <remarks>Nullable so a missing field reaches the validator and answers in the contract's format (CLAUDE.md).</remarks>
public sealed record StartUploadRequest(Guid? SpeakerId, string? FileName, int? PageCount)
{
    /// <summary>Turns the request into its command.</summary>
    /// <returns>The command.</returns>
    public StartPresentationUploadCommand ToCommand() => new(SpeakerId, FileName, PageCount);
}
