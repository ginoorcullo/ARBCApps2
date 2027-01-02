using System.Net.Http.Headers;
using Conference.Domain.References;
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
    /// <summary>Extra service changes a test class wants (for example a storage that fails).</summary>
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
    /// Deletes every question (queue entries first: questions with queue history can't be deleted before them) and resets
    /// the queue state to version 0 with the display off.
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
    }

    /// <summary>Signs a client in as someone with a role in Conference, with a token like identity's.</summary>
    /// <param name="client">The client.</param>
    /// <param name="level">Their role in Conference.</param>
    /// <param name="userId">Their account's ID; a new one when left out.</param>
    public static void SignIn(HttpClient client, AccessId level, Guid? userId = null) =>
        UseToken(client, TestHubTokens.Issue(level, userId));

    /// <summary>Sets the client's bearer token.</summary>
    /// <param name="client">The client.</param>
    /// <param name="accessToken">The access token, or null to sign the client out.</param>
    public static void UseToken(HttpClient client, string? accessToken) =>
        client.DefaultRequestHeaders.Authorization =
            accessToken is null ? null : new AuthenticationHeaderValue("Bearer", accessToken);
}
