using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Application.Abstractions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared.Infrastructure;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Runs the API in memory against the test container from <see cref="EndpointsFixture"/>.
/// </summary>
/// <remarks>
/// <c>ConnectionStrings:Default</c> stays the SSL placeholder, because the startup check requires
/// <c>SSL Mode=Require</c> and the container has no SSL. The real database is swapped in below instead.
/// </remarks>
/// <param name="environment">The hosting environment name.</param>
public class EndpointsApiFactory(string environment = "Development") : ApiFactory(environment)
{
    /// <summary>Extra service changes a test class wants (for example a capturing reset sender).</summary>
    public Action<IServiceCollection>? ConfigureServices { get; init; }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            // Since EF Core 9, AddDbContext keeps its setup in IDbContextOptionsConfiguration<T>. Removing only the
            // options would leave the placeholder UseNpgsql in place, so remove both.
            services.RemoveAll<DbContextOptions<ConferenceDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ConferenceDbContext>>();
            services.AddDbContext<ConferenceDbContext>((serviceProvider, options) => options
                .UseNpgsql(EndpointsFixture.ConnectionString, npgsql => npgsql.EnableRetryOnFailure())
                .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>()));

            ConfigureServices?.Invoke(services);
        });
    }

    /// <summary>
    /// Deletes every question (queue entries first: questions with queue history can't be deleted before them),
    /// resets the queue state to version 0 with the display off, and deletes every account (their details, refresh
    /// tokens and reset codes go with them, by cascade).
    /// </summary>
    /// <returns>A task that completes when the rows are gone.</returns>
    public async Task ResetDatabaseAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();
        await context.Database.ExecuteSqlRawAsync("DELETE FROM question.\"QuestionQueue\"", CancellationToken.None);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM question.\"QuestionPool\"", CancellationToken.None);
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE question.\"QueueState\" SET \"Version\" = 0, \"IsDisplayLive\" = false", CancellationToken.None);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM users.\"User\"", CancellationToken.None);
    }

    /// <summary>Stores an account directly, the way the seed-admin command or signup would.</summary>
    /// <param name="username">The username; the email is "&lt;username&gt;@example.com".</param>
    /// <param name="password">The plain password; stored hashed.</param>
    /// <param name="accessId">The access level.</param>
    /// <returns>The new user's id.</returns>
    public async Task<Guid> SeedUserAsync(string username, string password, AccessId accessId = AccessId.Host)
    {
        using IServiceScope scope = Services.CreateScope();
        IPasswordHasher hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();

        User user = User.Create(username, "Tester", $"{username}@example.com", username, accessId, hasher.Hash(password)).Value;
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    /// <summary>Signs in and returns the parsed response body.</summary>
    /// <param name="client">The client to use.</param>
    /// <param name="login">Email or username.</param>
    /// <param name="password">The password.</param>
    /// <returns>The access and refresh tokens.</returns>
    public static async Task<TestTokens> LoginAsync(HttpClient client, string login, string password)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/conference/auth/login", new { login, password });
        Assert.That((int)response.StatusCode, Is.EqualTo(200), await response.Content.ReadAsStringAsync());

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new TestTokens(
            body.RootElement.GetProperty("accessToken").GetString()!,
            body.RootElement.GetProperty("refreshToken").GetString()!);
    }

    /// <summary>Sets the client's bearer token.</summary>
    /// <param name="client">The client.</param>
    /// <param name="accessToken">The access token, or null to sign the client out.</param>
    public static void UseToken(HttpClient client, string? accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            accessToken is null ? null : new AuthenticationHeaderValue("Bearer", accessToken);
}

/// <summary>The tokens returned by login or refresh in an endpoint test.</summary>
/// <param name="AccessToken">The access token.</param>
/// <param name="RefreshToken">The refresh token.</param>
public sealed record TestTokens(string AccessToken, string RefreshToken);
