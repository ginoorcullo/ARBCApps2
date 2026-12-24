namespace Conference.Application.Presentations;

/// <summary>A Speaker account an Admin can upload for (feature 016, FR-008c).</summary>
/// <param name="Id">The account's id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
public sealed record SpeakerDto(Guid Id, string FirstName, string LastName)
{
    /// <summary>"First Last", as shown on the screens' status line.</summary>
    public string FullName => $"{FirstName} {LastName}";
}

/// <summary>A started upload.</summary>
/// <param name="UploadId">The id the pages and the completion refer to.</param>
public sealed record UploadStartedDto(Guid UploadId);

/// <summary>One page picture, to send as it is.</summary>
/// <param name="ContentType">Its media type.</param>
/// <param name="Content">Its bytes: the stored array itself, never copied (research R7).</param>
public sealed record PresentationPageDto(string ContentType, byte[] Content);
