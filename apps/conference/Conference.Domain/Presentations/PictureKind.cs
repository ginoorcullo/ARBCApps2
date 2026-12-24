namespace Conference.Domain.Presentations;

/// <summary>
/// Recognises the picture kinds a page may be, by its first bytes (feature 016, research R11). Pictures are never
/// decoded on the server: the first bytes and the declared content type are enough for FR-010a.
/// </summary>
public static class PictureKind
{
    /// <summary>JPEG's media type.</summary>
    public const string Jpeg = "image/jpeg";

    /// <summary>PNG's media type.</summary>
    public const string Png = "image/png";

    /// <summary>WebP's media type.</summary>
    public const string WebP = "image/webp";

    private static ReadOnlySpan<byte> JpegStart => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> PngStart => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> Riff => "RIFF"u8;

    private static ReadOnlySpan<byte> WebPMark => "WEBP"u8;

    /// <summary>The picture kind of <paramref name="content"/>, from its first bytes.</summary>
    /// <param name="content">The page's bytes.</param>
    /// <returns><see cref="Jpeg"/>, <see cref="Png"/> or <see cref="WebP"/>; otherwise <see langword="null"/>.</returns>
    public static string? Detect(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(JpegStart))
        {
            return Jpeg;
        }

        if (content.StartsWith(PngStart))
        {
            return Png;
        }

        if (content.Length >= 12 && content.StartsWith(Riff) && content.Slice(8, 4).SequenceEqual(WebPMark))
        {
            return WebP;
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="content"/> is an allowed picture and <paramref name="contentType"/> names the same kind.
    /// Parameters (<c>; charset=…</c>) and letter case in the content type are ignored.
    /// </summary>
    /// <param name="contentType">The declared content type.</param>
    /// <param name="content">The page's bytes.</param>
    /// <returns><see langword="true"/> when both agree on an allowed kind.</returns>
    public static bool Matches(string? contentType, ReadOnlySpan<byte> content)
    {
        string? detected = Detect(content);
        if (detected is null || string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        string mediaType = contentType.Split(';', 2)[0].Trim();
        return string.Equals(mediaType, detected, StringComparison.OrdinalIgnoreCase);
    }
}
