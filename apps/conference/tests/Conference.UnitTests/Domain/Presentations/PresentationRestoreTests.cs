using Conference.Domain.Common;
using Conference.Domain.Presentations;
using static Conference.UnitTests.Domain.Presentations.PresentationTestData;

namespace Conference.UnitTests.Domain.Presentations;

/// <summary>Rebuilding a presentation from storage after a restart (feature 018, data-model.md "Presentation").</summary>
public class PresentationRestoreTests
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly DateTimeOffset LastUsed = Now.AddHours(5);

    private static Result<Presentation> Restore(IReadOnlyList<PresentationPage> pages, PresentationLimits? limits = null) =>
        Presentation.Restore(Id, Owner, "Maria Santos", Admin, true, "talk.pdf", pages, Now, LastUsed, limits ?? Limits);

    private static PresentationPage Page(int number, long bytes = 100, string contentType = PictureKind.Jpeg) =>
        new(number, contentType, bytes);

    [Test]
    public void Restore_KeepsEveryDetail_AndOrdersThePages()
    {
        Result<Presentation> restored = Restore([Page(2, 20, PictureKind.Png), Page(1, 10), Page(3, 30, PictureKind.WebP)]);

        Assert.That(restored.IsSuccess, Is.True);
        Presentation presentation = restored.Value;
        Assert.Multiple(() =>
        {
            Assert.That(presentation.Id, Is.EqualTo(Id));
            Assert.That(presentation.OwnerId, Is.EqualTo(Owner));
            Assert.That(presentation.OwnerName, Is.EqualTo("Maria Santos"));
            Assert.That(presentation.UploadedById, Is.EqualTo(Admin));
            Assert.That(presentation.UploadedByAdmin, Is.True);
            Assert.That(presentation.FileName, Is.EqualTo("talk.pdf"));
            Assert.That(presentation.UploadedAt, Is.EqualTo(Now));
            Assert.That(presentation.LastUsedAt, Is.EqualTo(LastUsed));
            Assert.That(presentation.Pages.Select(page => page.Number), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(presentation.TotalBytes, Is.EqualTo(60));
        });
    }

    [Test]
    public void Restore_OfACompletedUpload_GivesItBack()
    {
        Presentation original = Build(Owner, pageCount: 4);

        Presentation restored = Presentation.Restore(
            original.Id, original.OwnerId, original.OwnerName, original.UploadedById, original.UploadedByAdmin,
            original.FileName, original.Pages, original.UploadedAt, original.LastUsedAt, Limits).Value;

        Assert.Multiple(() =>
        {
            Assert.That(restored.Id, Is.EqualTo(original.Id));
            Assert.That(restored.Pages, Is.EqualTo(original.Pages));
            Assert.That(restored.TotalBytes, Is.EqualTo(original.TotalBytes));
        });
    }

    [Test]
    public void Restore_NoPages_IsCorrupt() =>
        Assert.That(Restore([]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_AGap_IsCorrupt() =>
        Assert.That(Restore([Page(1), Page(3)]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_ADuplicateNumber_IsCorrupt() =>
        Assert.That(Restore([Page(1), Page(2), Page(2)]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_NotStartingAtOne_IsCorrupt() =>
        Assert.That(Restore([Page(0), Page(1)]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_MoreThanMaxPages_IsCorrupt()
    {
        PresentationLimits two = Limits with { MaxPages = 2 };

        Assert.Multiple(() =>
        {
            Assert.That(Restore([Page(1), Page(2)], two).IsSuccess, Is.True, "exactly at the limit");
            Assert.That(Restore([Page(1), Page(2), Page(3)], two).Error, Is.EqualTo(PresentationErrors.Corrupt));
        });
    }

    [Test]
    public void Restore_AnEmptyPage_IsCorrupt() =>
        Assert.That(Restore([Page(1, bytes: 0)]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_APageOverTheLimit_IsCorrupt()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Restore([Page(1, Limits.MaxBytesPerPage)]).IsSuccess, Is.True, "exactly at the limit");
            Assert.That(Restore([Page(1, Limits.MaxBytesPerPage + 1)]).Error, Is.EqualTo(PresentationErrors.Corrupt));
        });
    }

    [Test]
    public void Restore_ATotalOverThePresentationLimit_IsCorrupt()
    {
        PresentationLimits small = Limits with { MaxBytesPerPage = 100, MaxBytesPerPresentation = 250 };

        Assert.Multiple(() =>
        {
            Assert.That(Restore([Page(1, 100), Page(2, 100), Page(3, 50)], small).IsSuccess, Is.True, "exactly at the limit");
            Assert.That(Restore([Page(1, 100), Page(2, 100), Page(3, 51)], small).Error, Is.EqualTo(PresentationErrors.Corrupt));
        });
    }

    [TestCase("image/gif")]
    [TestCase("IMAGE/JPEG")]
    [TestCase("")]
    public void Restore_AnotherContentType_IsCorrupt(string contentType) =>
        Assert.That(Restore([Page(1, contentType: contentType)]).Error, Is.EqualTo(PresentationErrors.Corrupt));

    [Test]
    public void Restore_NullsFromABrokenFile_AreCorrupt()
    {
        // JSON can hold nulls where the types say there are none; the loader passes them through as read.
        Assert.Multiple(() =>
        {
            Assert.That(Presentation.Restore(Id, Owner, null!, Admin, false, "talk.pdf", [Page(1)], Now, Now, Limits).Error, Is.EqualTo(PresentationErrors.Corrupt));
            Assert.That(Presentation.Restore(Id, Owner, "Maria", Admin, false, null!, [Page(1)], Now, Now, Limits).Error, Is.EqualTo(PresentationErrors.Corrupt));
            Assert.That(Presentation.Restore(Id, Owner, "Maria", Admin, false, "talk.pdf", null!, Now, Now, Limits).Error, Is.EqualTo(PresentationErrors.Corrupt));
            Assert.That(Presentation.Restore(Id, Owner, "Maria", Admin, false, "talk.pdf", [null!], Now, Now, Limits).Error, Is.EqualTo(PresentationErrors.Corrupt));
            Assert.That(Presentation.Restore(Guid.Empty, Owner, "Maria", Admin, false, "talk.pdf", [Page(1)], Now, Now, Limits).Error, Is.EqualTo(PresentationErrors.Corrupt));
        });
    }

    [Test]
    public void Corrupt_IsInternal_AndStorageUnavailable_IsUnavailable()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PresentationErrors.StorageUnavailable.Code, Is.EqualTo("Presentation.StorageUnavailable"));
            Assert.That(PresentationErrors.StorageUnavailable.Type, Is.EqualTo(ErrorType.Unavailable));
            Assert.That(PresentationErrors.Corrupt.Code, Is.EqualTo("Presentation.Corrupt"));
        });
    }
}
