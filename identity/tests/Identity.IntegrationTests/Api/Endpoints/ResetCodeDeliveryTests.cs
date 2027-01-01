using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Identity.Application.Abstractions;
using Identity.Domain.Accounts;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>
/// What a requested reset does with the senders the API really uses: in Development the code is in the log, and on a hosted
/// service nothing happens.
/// </summary>
public partial class ResetCodeDeliveryTests
{
    private const string NewPassword = "a whole new password";

    // A reset code is 32 random bytes as Base64Url text. Nothing else in the log has this shape.
    [GeneratedRegex("(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{43}(?![A-Za-z0-9_-])")]
    private static partial Regex SecretShape();

    private static string[] SecretsIn(CapturingLoggerProvider log) =>
        log.Messages.SelectMany(message => SecretShape().Matches(message)).Select(match => match.Value).ToArray();

    private static EndpointsApiFactory NewFactory(string environment, CapturingLoggerProvider log) =>
        new(environment) { ConfigureServices = services => services.AddSingleton<ILoggerProvider>(log) };

    private static Task<HttpResponseMessage> ForgotAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/identity/auth/forgot-password", new { email = "ana@example.com" });

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, string code) =>
        client.PostAsJsonAsync("/api/identity/auth/reset-password", new { code, newPassword = NewPassword });

    [Test]
    public async Task InDevelopment_TheCodeInTheLogSetsANewPassword()
    {
        CapturingLoggerProvider log = new();
        using EndpointsApiFactory factory = NewFactory("Development", log);
        using HttpClient client = factory.CreateClient();
        await factory.ResetDatabaseAsync();
        await factory.SeedUserAsync("ana", "correct horse battery");

        using HttpResponseMessage forgot = await ForgotAsync(client);
        string[] secrets = SecretsIn(log);
        Assert.That(secrets, Has.Length.EqualTo(1));
        using HttpResponseMessage reset = await ResetAsync(client, secrets[0]);

        Assert.Multiple(() =>
        {
            Assert.That(forgot.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    public async Task OutsideDevelopment_NoCodeIsMadeOrLogged_AndTheOneAHubAdminHandedOverKeepsWorking()
    {
        CapturingLoggerProvider log = new();
        using EndpointsApiFactory factory = NewFactory("Production", log);
        using HttpClient client = factory.CreateClient();
        await factory.ResetDatabaseAsync();
        Guid anaId = await factory.SeedUserAsync("ana", "correct horse battery");
        string handedOver = await StoreCodeByHubAdminAsync(factory, anaId);

        using HttpResponseMessage forgot = await ForgotAsync(client);
        List<PasswordResetCode> stored = await factory.ReadAsync(
            context => context.PasswordResetCodes.AsNoTracking().ToListAsync(CancellationToken.None));
        using HttpResponseMessage reset = await ResetAsync(client, handedOver);

        Assert.Multiple(() =>
        {
            Assert.That(forgot.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(stored, Has.Count.EqualTo(1));
            Assert.That(stored[0].CancelledAt, Is.Null);
            Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(log.Messages, Has.Some.Contains(anaId.ToString()), "The log must be captured, or the next check proves nothing.");
            Assert.That(SecretsIn(log), Is.Empty);
        });
    }

    private static async Task<string> StoreCodeByHubAdminAsync(EndpointsApiFactory factory, Guid userId)
    {
        GeneratedSecret secret = factory.Services.GetRequiredService<ISecretGenerator>().Create();
        await factory.ReadAsync(context =>
        {
            context.PasswordResetCodes.Add(
                PasswordResetCode.Issue(userId, secret.Hash, DateTimeOffset.UtcNow.AddMinutes(30), requestedByAdmin: true));
            return context.SaveChangesAsync(CancellationToken.None);
        });
        return secret.Value;
    }
}
