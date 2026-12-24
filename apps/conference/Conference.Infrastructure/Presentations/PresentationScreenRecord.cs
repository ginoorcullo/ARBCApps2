using System.Text.Json;
using System.Text.Json.Serialization;
using Conference.Domain.Presentations;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// What's on screen, as kept in <c>screen.json</c> (feature 018, data-model.md "Screen record"). Only the presentation
/// and the page: the owner and page count come from the restored presentation.
/// </summary>
/// <param name="PresentationId">The presentation on screen, or <see langword="null"/> for nothing.</param>
/// <param name="PageNumber">The page on screen; absent when nothing is.</param>
/// <param name="SavedAt">
/// When this state was set, so a newly started copy can tell whether the copy it replaces saved something newer
/// (research R6, "Catching up after a deploy").
/// </param>
public sealed record PresentationScreenRecord(
    Guid? PresentationId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PageNumber,
    DateTimeOffset SavedAt)
{
    /// <summary>The content type <c>screen.json</c> is stored with.</summary>
    public const string ContentType = "application/json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Describes a screen state.</summary>
    /// <param name="current">What's on screen, or <see langword="null"/>.</param>
    /// <param name="savedAt">When it was set.</param>
    /// <returns>The record.</returns>
    public static PresentationScreenRecord From(OnScreen? current, DateTimeOffset savedAt) =>
        new(current?.PresentationId, current?.PageNumber, savedAt);

    /// <summary>Writes the record as UTF-8 JSON.</summary>
    /// <returns>The bytes to store.</returns>
    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    /// <summary>Reads a stored record.</summary>
    /// <param name="json">The stored bytes.</param>
    /// <returns>The record, or <see langword="null"/> when the bytes aren't one.</returns>
    public static PresentationScreenRecord? Read(ReadOnlySpan<byte> json)
    {
        try
        {
            PresentationScreenRecord? record = JsonSerializer.Deserialize<PresentationScreenRecord>(json, Json);
            return record is null || record.SavedAt == default || (record.PresentationId is not null && record.PageNumber is null)
                ? null
                : record;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The on-screen state this record names, if the presentation exists and the page is in range.</summary>
    /// <param name="find">Finds a presentation by id.</param>
    /// <returns>What to show, or <see langword="null"/> for nothing (also when the record no longer fits).</returns>
    public OnScreen? ToOnScreen(Func<Guid, Presentation?> find)
    {
        if (PresentationId is not Guid id || PageNumber is not int page)
        {
            return null;
        }

        Presentation? presentation = find(id);
        return presentation is null || page < 1 || page > presentation.Pages.Count
            ? null
            : new OnScreen(presentation.Id, presentation.OwnerId, presentation.OwnerName, page, presentation.Pages.Count);
    }
}
