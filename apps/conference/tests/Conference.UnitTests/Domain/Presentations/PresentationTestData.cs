using Conference.Domain.Common;
using Conference.Domain.Presentations;

namespace Conference.UnitTests.Domain.Presentations;

/// <summary>Pictures, limits and presentations for the presentation tests.</summary>
internal static class PresentationTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    /// <summary>The default limits (016 research R13, 018 data-model.md "Settings").</summary>
    public static readonly PresentationLimits Limits = new(
        MaxPages: 200,
        MaxBytesPerPage: 4_194_304,
        MaxBytesPerPresentation: 41_943_040,
        MaxTotalBytes: 1_073_741_824,
        IdleRemoval: TimeSpan.FromHours(168),
        UploadIdle: TimeSpan.FromMinutes(10));

    /// <summary>A "JPEG" of <paramref name="size"/> bytes: the right first bytes, then filler.</summary>
    public static byte[] Jpeg(int size = 16)
    {
        byte[] bytes = new byte[Math.Max(size, 3)];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }

    /// <summary>A "PNG" of <paramref name="size"/> bytes.</summary>
    public static byte[] Png(int size = 16)
    {
        byte[] bytes = new byte[Math.Max(size, 8)];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        return bytes;
    }

    /// <summary>A "WebP" of <paramref name="size"/> bytes.</summary>
    public static byte[] WebP(int size = 16)
    {
        byte[] bytes = new byte[Math.Max(size, 12)];
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    /// <summary>A started upload for <paramref name="ownerId"/>.</summary>
    public static PresentationUpload StartUpload(Guid ownerId, int pageCount = 3, string ownerName = "Maria Santos") =>
        PresentationUpload.Start(ownerId, ownerName, ownerId, false, "talk.pdf", pageCount, Limits, Now).Value;

    /// <summary>A complete presentation of <paramref name="pageCount"/> JPEG pages for <paramref name="ownerId"/>.</summary>
    public static Presentation Build(Guid ownerId, int pageCount = 3, string ownerName = "Maria Santos")
    {
        PresentationUpload upload = StartUpload(ownerId, pageCount, ownerName);
        for (int number = 1; number <= pageCount; number++)
        {
            Result added = upload.AddPage(number, PictureKind.Jpeg, Jpeg(), Limits, Now);
            Assert.That(added.IsSuccess, Is.True, $"page {number}");
        }

        return upload.Complete(Now).Value;
    }
}
