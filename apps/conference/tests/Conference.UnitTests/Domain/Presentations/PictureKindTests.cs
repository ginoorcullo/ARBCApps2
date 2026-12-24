using Conference.Domain.Presentations;
using static Conference.UnitTests.Domain.Presentations.PresentationTestData;

namespace Conference.UnitTests.Domain.Presentations;

/// <summary>Recognising page pictures by their first bytes (feature 016, research R11).</summary>
public class PictureKindTests
{
    [Test]
    public void Detect_RecognisesTheThreeKinds()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PictureKind.Detect(Jpeg()), Is.EqualTo(PictureKind.Jpeg));
            Assert.That(PictureKind.Detect(Png()), Is.EqualTo(PictureKind.Png));
            Assert.That(PictureKind.Detect(WebP()), Is.EqualTo(PictureKind.WebP));
        });
    }

    [Test]
    public void Detect_RefusesEverythingElse()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PictureKind.Detect("%PDF-1.7"u8), Is.Null, "PDF");
            Assert.That(PictureKind.Detect("GIF89a"u8), Is.Null, "GIF");
            Assert.That(PictureKind.Detect([]), Is.Null, "empty");
            Assert.That(PictureKind.Detect([0xFF, 0xD8]), Is.Null, "too short for JPEG");
            Assert.That(PictureKind.Detect("RIFF0000WAVE"u8), Is.Null, "a RIFF that isn't WebP");
        });
    }

    [TestCase("image/jpeg")]
    [TestCase("IMAGE/JPEG")]
    [TestCase("image/jpeg; charset=binary")]
    public void Matches_IgnoresCaseAndParameters(string contentType) =>
        Assert.That(PictureKind.Matches(contentType, Jpeg()), Is.True);

    [Test]
    public void Matches_RefusesAMismatchOrNothing()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PictureKind.Matches("image/png", Jpeg()), Is.False, "JPEG labelled PNG");
            Assert.That(PictureKind.Matches(null, Jpeg()), Is.False, "no content type");
            Assert.That(PictureKind.Matches("image/jpeg", "%PDF"u8), Is.False, "PDF labelled JPEG");
        });
    }
}
