namespace Conference.Domain.Presentations;

/// <summary>
/// One page of a presentation: a picture prepared on the uploading device (feature 016, FR-006). Since feature 018 it
/// holds only the picture's details; the bytes live in storage, written by the store once the Domain accepted them.
/// </summary>
/// <param name="Number">The page number, from 1.</param>
/// <param name="ContentType"><c>image/jpeg</c>, <c>image/png</c> or <c>image/webp</c>, as detected from the bytes.</param>
/// <param name="Bytes">The picture's size: 1 to <c>MaxBytesPerPage</c>.</param>
public sealed record PresentationPage(int Number, string ContentType, long Bytes);
