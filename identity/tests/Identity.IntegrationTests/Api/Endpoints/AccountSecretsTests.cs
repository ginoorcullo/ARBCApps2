using System.Net;
using System.Net.Http.Json;
using Identity.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>
/// Managing accounts never shows a password, a password hash or a code, in an answer or in the log. The one exception is the
/// answer that hands the hub admin a new code.
/// </summary>
public class AccountSecretsTests : HubAdminEndpointsTestBase
{
    private const string FirstPassword = "ben his first password";

    private Task<HttpResponseMessage> CreateBenAsync(string email = "ben@example.com") =>
        Boss.PostAsJsonAsync("/api/identity/accounts", new
        {
            firstName = "Ben",
            lastName = "Cruz",
            email,
            username = "ben",
            password = FirstPassword,
            roles = new { conference = "Host" },
        });

    private Task<string[]> StoredHashesAsync() => Factory.ReadAsync(
        context => context.Users.AsNoTracking().Select(user => user.Details.Password).ToArrayAsync(CancellationToken.None));

    [Test]
    public async Task EveryUseCase_KeepsItsSecrets()
    {
        List<string> answers = [];
        async Task<HttpResponseMessage> KeepAsync(Task<HttpResponseMessage> sending)
        {
            HttpResponseMessage response = await sending;
            string body = await response.Content.ReadAsStringAsync();
            Assert.That(response.IsSuccessStatusCode, Is.True, body);
            answers.Add(body);
            return response;
        }

        using HttpResponseMessage created = await KeepAsync(CreateBenAsync());
        Guid benId = (await BodyAsync(created)).GetProperty("id").GetGuid();
        using HttpResponseMessage given = await KeepAsync(GiveRoleAsync(benId, "hub", "Admin"));
        using HttpResponseMessage changed = await KeepAsync(GiveRoleAsync(benId, "conference", "Speaker"));
        using HttpResponseMessage removed = await KeepAsync(RemoveRoleAsync(benId, "conference"));
        using HttpResponseMessage codeAnswer = await CreateResetCodeAsync(benId);
        using HttpResponseMessage off = await KeepAsync(SetActiveAsync(benId, false));
        using HttpResponseMessage on = await KeepAsync(SetActiveAsync(benId, true));
        using HttpResponseMessage accounts = await KeepAsync(Boss.GetAsync("/api/identity/accounts"));
        using HttpResponseMessage apps = await KeepAsync(Boss.GetAsync("/api/identity/apps"));

        string code = (await BodyAsync(codeAnswer)).GetProperty("code").GetString() ?? string.Empty;
        string codeHash = Factory.Services.GetRequiredService<ISecretGenerator>().Hash(code);
        string[] passwordHashes = await StoredHashesAsync();
        string codeAnswerText = await codeAnswer.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(code, Has.Length.EqualTo(43));
            Assert.That(passwordHashes, Has.Length.EqualTo(2));
            Assert.That(Log.Messages, Has.Some.Contains(benId.ToString()), "The log must be captured, or the next checks prove nothing.");
            foreach (string secret in (string[])[FirstPassword, code, codeHash, .. passwordHashes])
            {
                Assert.That(answers, Has.None.Contains(secret));
                Assert.That(Log.Messages, Has.None.Contains(secret));
            }

            Assert.That(codeAnswerText, Does.Not.Contain(codeHash));
        });
    }

    [Test]
    public async Task AFailedSave_WritesNoHashEither()
    {
        // A database error lists what went wrong, and could easily take the values along.
        BeforeNextSave = async () =>
        {
            using HttpResponseMessage other = await CreateBenAsync("other@example.com");
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        };

        using HttpResponseMessage response = await CreateBenAsync();

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Auth.UsernameTaken");
        Assert.Multiple(() =>
        {
            Assert.That(Log.Messages, Has.Some.Contains("IX_User_Username"), "The error must be in the log, or the next checks prove nothing.");
            Assert.That(Log.Messages, Has.None.Contains(FirstPassword));
            // How every hash of this hasher begins. The refused one isn't stored, so its exact value isn't known here.
            Assert.That(Log.Messages, Has.None.Contains("AQAAAA"));
        });
    }

    [Test]
    public async Task EveryHash_BeginsTheWayTheTestAboveExpects() =>
        Assert.That(await StoredHashesAsync(), Is.Not.Empty.And.All.StartsWith("AQAAAA"));
}
