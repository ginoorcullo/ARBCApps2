using System.Net;
using System.Text.Json;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Verifies the Swagger explorer is served in Development only and describes all operations.
/// </summary>
public class SwaggerTests
{
    /// <summary>
    /// Operations that still answer 501 ("METHOD /path", lower case). Every auth operation (feature 004, SC-008) and
    /// every question operation (feature 005) is built, so none remain. The test keeps checking that no placeholder
    /// sneaks back in.
    /// </summary>
    private static readonly string[] NotBuiltYet = [];

    private static async Task<JsonDocument> SwaggerDocumentAsync()
    {
        using ApiFactory factory = new("Development");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Development_SwaggerDocument_ListsAllOperations_OnlyUnbuiltOnesAnswer501()
    {
        using JsonDocument document = await SwaggerDocumentAsync();

        Dictionary<string, bool> operations = document.RootElement.GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => (
                Key: $"{method.Name} {path.Name}".ToLowerInvariant(),
                Has501: method.Value.GetProperty("responses").TryGetProperty("501", out _))))
            .ToDictionary(operation => operation.Key, operation => operation.Has501);

        Assert.Multiple(() =>
        {
            // 8 auth + 9 question + 3 display + 11 presentation operations (ListSpeakers since feature 017).
            Assert.That(operations, Has.Count.EqualTo(31));
            Assert.That(operations.Where(o => o.Value).Select(o => o.Key), Is.EquivalentTo(NotBuiltYet));
        });
    }

    [Test]
    public async Task Development_SwaggerDocument_HasBearerScheme()
    {
        using JsonDocument document = await SwaggerDocumentAsync();

        JsonElement scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Multiple(() =>
        {
            Assert.That(scheme.GetProperty("type").GetString(), Is.EqualTo("http"));
            Assert.That(scheme.GetProperty("scheme").GetString(), Is.EqualTo("bearer"));
        });
    }

    [Test]
    public async Task Development_SwaggerPage_IsServed()
    {
        using ApiFactory factory = new("Development");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/swagger/index.html");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("/swagger/v1/swagger.json")]
    [TestCase("/swagger/index.html")]
    public async Task Production_SwaggerIsNotAvailable(string path)
    {
        using ApiFactory factory = new("Production");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
