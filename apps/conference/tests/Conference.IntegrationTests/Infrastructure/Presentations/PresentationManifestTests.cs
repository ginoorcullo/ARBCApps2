using System.Text;
using System.Text.Json.Nodes;
using Conference.Application.Abstractions;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Presentations;

namespace Conference.IntegrationTests.Infrastructure.Presentations;

/// <summary>The stored format of a presentation's details and the bucket's keys (feature 018, data-model.md "Manifest").</summary>
public class PresentationManifestTests
{
    private static readonly DateTimeOffset UploadedAt = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly PresentationLimits Limits = new PresentationOptions().ToLimits();

    private static Presentation NewPresentation(bool byAdmin = false)
    {
        Guid owner = Guid.NewGuid();
        PresentationUpload upload = PresentationUpload.Start(
            owner, "Maria Santos", byAdmin ? Guid.NewGuid() : owner, byAdmin, " talk.pdf ", 2, Limits, UploadedAt).Value;
        upload.AddPage(1, PictureKind.Jpeg, [0xFF, 0xD8, 0xFF, 0x00], Limits, UploadedAt);
        upload.AddPage(2, PictureKind.Png, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00], Limits, UploadedAt);
        Presentation presentation = upload.Complete(UploadedAt).Value;
        presentation.Touch(UploadedAt.AddHours(5));
        return presentation;
    }

    [Test]
    public void RoundTrip_KeepsEveryDetail()
    {
        Presentation original = NewPresentation(byAdmin: true);

        Result<Presentation> read = PresentationManifest.Read(PresentationManifest.From(original).ToJson(), Limits);

        Assert.That(read.IsSuccess, Is.True);
        Presentation restored = read.Value;
        Assert.Multiple(() =>
        {
            Assert.That(restored.Id, Is.EqualTo(original.Id));
            Assert.That(restored.OwnerId, Is.EqualTo(original.OwnerId));
            Assert.That(restored.OwnerName, Is.EqualTo("Maria Santos"));
            Assert.That(restored.UploadedById, Is.EqualTo(original.UploadedById));
            Assert.That(restored.UploadedByAdmin, Is.True);
            Assert.That(restored.FileName, Is.EqualTo("talk.pdf"));
            Assert.That(restored.UploadedAt, Is.EqualTo(UploadedAt));
            Assert.That(restored.LastUsedAt, Is.EqualTo(UploadedAt.AddHours(5)));
            Assert.That(restored.Pages, Is.EqualTo(original.Pages));
            Assert.That(restored.TotalBytes, Is.EqualTo(13));
        });
    }

    [Test]
    public void Json_UsesTheNamesInTheDataModel()
    {
        JsonObject json = JsonNode.Parse(PresentationManifest.From(NewPresentation()).ToJson())!.AsObject();

        Assert.Multiple(() =>
        {
            Assert.That(
                json.Select(property => property.Key),
                Is.EqualTo(new[] { "version", "id", "ownerId", "ownerName", "uploadedById", "uploadedByAdmin", "fileName", "uploadedAt", "lastUsedAt", "pages" }));
            Assert.That(json["version"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(json["pages"]![0]!.AsObject().Select(property => property.Key), Is.EqualTo(new[] { "number", "contentType", "bytes" }));
            Assert.That(json["pages"]![1]!["contentType"]!.GetValue<string>(), Is.EqualTo(PictureKind.Png));
        });
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("{\"version\":1}")]
    public void Garbage_IsCorrupt(string text)
    {
        Result<Presentation> read = PresentationManifest.Read(Encoding.UTF8.GetBytes(text), Limits);

        Assert.That(read.Error, Is.EqualTo(PresentationErrors.Corrupt));
    }

    [Test]
    public void AnotherVersion_IsCorrupt()
    {
        JsonObject json = JsonNode.Parse(PresentationManifest.From(NewPresentation()).ToJson())!.AsObject();
        json["version"] = 2;

        Result<Presentation> read = PresentationManifest.Read(Encoding.UTF8.GetBytes(json.ToJsonString()), Limits);

        Assert.That(read.Error, Is.EqualTo(PresentationErrors.Corrupt));
    }

    [Test]
    public void ANullPage_IsCorrupt()
    {
        JsonObject json = JsonNode.Parse(PresentationManifest.From(NewPresentation()).ToJson())!.AsObject();
        json["pages"]![1] = null;

        Result<Presentation> read = PresentationManifest.Read(Encoding.UTF8.GetBytes(json.ToJsonString()), Limits);

        Assert.That(read.Error, Is.EqualTo(PresentationErrors.Corrupt));
    }

    [Test]
    public void APageOverTheLimit_IsCorrupt()
    {
        JsonObject json = JsonNode.Parse(PresentationManifest.From(NewPresentation()).ToJson())!.AsObject();
        json["pages"]![0]!["bytes"] = Limits.MaxBytesPerPage + 1;

        Result<Presentation> read = PresentationManifest.Read(Encoding.UTF8.GetBytes(json.ToJsonString()), Limits);

        Assert.That(read.Error, Is.EqualTo(PresentationErrors.Corrupt));
    }

    [Test]
    public void Keys_FollowTheStorageLayout()
    {
        Guid id = Guid.Parse("0F8FAD5B-D9CB-469F-A165-70867728950E");

        Assert.Multiple(() =>
        {
            Assert.That(PresentationKeys.Manifest(id), Is.EqualTo("manifests/0f8fad5b-d9cb-469f-a165-70867728950e.json"));
            Assert.That(PresentationKeys.Page(id, 12), Is.EqualTo("presentations/0f8fad5b-d9cb-469f-a165-70867728950e/pages/12"));
            Assert.That(PresentationKeys.UploadPage(id, 1), Is.EqualTo("uploads/0f8fad5b-d9cb-469f-a165-70867728950e/pages/1"));
            Assert.That(PresentationKeys.Screen, Is.EqualTo("screen.json"));
            Assert.That(PresentationKeys.Pages(id, 2), Is.EqualTo(new[] { PresentationKeys.Page(id, 1), PresentationKeys.Page(id, 2) }));
        });
    }

    [Test]
    public void Keys_ReadTheIdBack_AndRejectOtherKeys()
    {
        Guid id = Guid.NewGuid();

        Assert.Multiple(() =>
        {
            Assert.That(PresentationKeys.TryReadManifestId(PresentationKeys.Manifest(id), out Guid fromManifest), Is.True);
            Assert.That(fromManifest, Is.EqualTo(id));
            Assert.That(PresentationKeys.TryReadPresentationId(PresentationKeys.Page(id, 3), out Guid fromPage), Is.True);
            Assert.That(fromPage, Is.EqualTo(id));
            Assert.That(PresentationKeys.TryReadManifestId("manifests/not-a-guid.json", out _), Is.False);
            Assert.That(PresentationKeys.TryReadManifestId($"manifests/{id:D}.txt", out _), Is.False);
            Assert.That(PresentationKeys.TryReadPresentationId("presentations/stray", out _), Is.False);
            Assert.That(PresentationKeys.TryReadPresentationId(PresentationKeys.UploadPage(id, 1), out _), Is.False);
        });
    }
}
