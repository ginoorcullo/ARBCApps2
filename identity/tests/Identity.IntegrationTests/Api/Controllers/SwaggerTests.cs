using System.Net;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Controllers;

/// <summary>
/// Verifies the Swagger explorer is served in Development only and describes all operations.
/// </summary>
public class SwaggerTests
{
    private static async Task<JsonDocument> SwaggerDocumentAsync()
    {
        using ApiFactory factory = new("Development");
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Development_SwaggerDocument_ListsAllOperations()
    {
        using JsonDocument document = await SwaggerDocumentAsync();

        IEnumerable<string> operations = document.RootElement.GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => $"{method.Name} {path.Name}".ToLowerInvariant()));

        Assert.That(operations, Is.EquivalentTo(new[]
        {
            "post /api/identity/auth/login",
            "post /api/identity/auth/refresh-token",
            "post /api/identity/auth/logout",
            "get /api/identity/auth/me",
            "post /api/identity/auth/change-password",
            "post /api/identity/auth/forgot-password",
            "post /api/identity/auth/reset-password",
            "get /api/identity/apps",
            "get /api/identity/apps/{app}/people",
            "get /api/identity/accounts",
            "post /api/identity/accounts",
            "put /api/identity/accounts/{id}/roles/{app}",
            "delete /api/identity/accounts/{id}/roles/{app}",
            "put /api/identity/accounts/{id}/active",
            "post /api/identity/accounts/{id}/reset-code",
        }));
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
