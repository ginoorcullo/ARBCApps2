using Conference.Domain.Common;
using Conference.Domain.Presentations;
using static Conference.UnitTests.Domain.Presentations.PresentationTestData;

namespace Conference.UnitTests.Domain.Presentations;

/// <summary>An upload in progress: page checks, limits and completion (feature 016, FR-007b, FR-010a).</summary>
public class PresentationUploadTests
{
    private static readonly Guid Owner = Guid.NewGuid();

    [TestCase(1, true)]
    [TestCase(200, true)]
    [TestCase(0, false)]
    [TestCase(201, false)]
    public void Start_ChecksThePageCount(int pageCount, bool allowed)
    {
        Result<PresentationUpload> started = PresentationUpload.Start(Owner, "Maria Santos", Owner, false, " talk.pdf ", pageCount, Limits, Now);

        Assert.That(started.IsSuccess, Is.EqualTo(allowed));
        if (allowed)
        {
            Assert.That(started.Value.FileName, Is.EqualTo("talk.pdf"), "trimmed");
        }
        else
        {
            Assert.That(started.Error, Is.EqualTo(PresentationErrors.TooManyPages));
        }
    }

    [TestCase(0)]
    [TestCase(4)]
    public void AddPage_RefusesANumberOutsideThePageCount(int number) =>
        Assert.That(StartUpload(Owner).AddPage(number, PictureKind.Jpeg, Jpeg(), Limits, Now).Error, Is.EqualTo(PresentationErrors.PageOutOfRange));

    [Test]
    public void AddPage_AcceptsExactlyThePageLimit_AndRefusesOneByteMore()
    {
        PresentationUpload upload = StartUpload(Owner);
        int limit = (int)Limits.MaxBytesPerPage;

        Assert.Multiple(() =>
        {
            Assert.That(upload.AddPage(1, PictureKind.Jpeg, Jpeg(limit), Limits, Now).IsSuccess, Is.True);
            Assert.That(upload.AddPage(2, PictureKind.Jpeg, Jpeg(limit + 1), Limits, Now).Error, Is.EqualTo(PresentationErrors.PageTooLarge));
        });
    }

    [Test]
    public void AddPage_RefusesBytesThatArentAPicture() =>
        Assert.That(StartUpload(Owner).AddPage(1, PictureKind.Jpeg, "%PDF-1.7 not a picture"u8.ToArray(), Limits, Now).Error, Is.EqualTo(PresentationErrors.PageNotPicture));

    [Test]
    public void AddPage_RefusesThePresentationLimit_OneBytePast()
    {
        PresentationLimits small = Limits with { MaxBytesPerPage = 100, MaxBytesPerPresentation = 250 };
        PresentationUpload upload = PresentationUpload.Start(Owner, "Maria Santos", Owner, false, "talk.pdf", 3, small, Now).Value;

        Assert.Multiple(() =>
        {
            Assert.That(upload.AddPage(1, PictureKind.Jpeg, Jpeg(100), small, Now).IsSuccess, Is.True);
            Assert.That(upload.AddPage(2, PictureKind.Jpeg, Jpeg(100), small, Now).IsSuccess, Is.True);
            Assert.That(upload.AddPage(3, PictureKind.Jpeg, Jpeg(51), small, Now).Error, Is.EqualTo(PresentationErrors.TooLarge));
            Assert.That(upload.AddPage(3, PictureKind.Jpeg, Jpeg(50), small, Now).IsSuccess, Is.True, "exactly at the limit");
        });
    }

    [Test]
    public void AddPage_SameNumberAgain_ReplacesWithoutCountingTwice()
    {
        PresentationUpload upload = StartUpload(Owner);

        upload.AddPage(1, PictureKind.Jpeg, Jpeg(100), Limits, Now);
        upload.AddPage(1, PictureKind.Png, Png(40), Limits, Now);

        Assert.Multiple(() =>
        {
            Assert.That(upload.ReceivedBytes, Is.EqualTo(40));
            Assert.That(upload.Received[1], Is.EqualTo(new PresentationPage(1, PictureKind.Png, 40)), "details only, the new size");
            Assert.That(upload.GrowthIfAdded(1, Jpeg(100)), Is.EqualTo(60));
        });
    }

    [Test]
    public void Complete_WithAGap_IsIncomplete()
    {
        PresentationUpload upload = StartUpload(Owner);
        upload.AddPage(1, PictureKind.Jpeg, Jpeg(), Limits, Now);
        upload.AddPage(3, PictureKind.Jpeg, Jpeg(), Limits, Now);

        Assert.That(upload.Complete(Now).Error, Is.EqualTo(PresentationErrors.UploadIncomplete));
    }

    [Test]
    public void Complete_GivesThePagesInOrder_AndTheirTotal()
    {
        PresentationUpload upload = StartUpload(Owner);
        upload.AddPage(3, PictureKind.Jpeg, Jpeg(30), Limits, Now);
        upload.AddPage(1, PictureKind.Jpeg, Jpeg(10), Limits, Now);
        upload.AddPage(2, PictureKind.WebP, WebP(20), Limits, Now);

        Presentation presentation = upload.Complete(Now.AddMinutes(1)).Value;

        Assert.Multiple(() =>
        {
            Assert.That(presentation.Pages, Is.EqualTo(new[]
            {
                new PresentationPage(1, PictureKind.Jpeg, 10),
                new PresentationPage(2, PictureKind.WebP, 20),
                new PresentationPage(3, PictureKind.Jpeg, 30),
            }));
            Assert.That(presentation.TotalBytes, Is.EqualTo(60));
            Assert.That(presentation.OwnerId, Is.EqualTo(Owner));
            Assert.That(presentation.UploadedAt, Is.EqualTo(Now.AddMinutes(1)));
            Assert.That(presentation.LastUsedAt, Is.EqualTo(Now.AddMinutes(1)));
            Assert.That(presentation.Id, Is.Not.EqualTo(upload.Id));
        });
    }

    [Test]
    public void IsIdle_AfterTheQuietSpell()
    {
        PresentationUpload upload = StartUpload(Owner);

        Assert.Multiple(() =>
        {
            Assert.That(upload.IsIdle(Now.AddMinutes(9), Limits.UploadIdle), Is.False);
            Assert.That(upload.IsIdle(Now.AddMinutes(10), Limits.UploadIdle), Is.True);
        });
    }
}
