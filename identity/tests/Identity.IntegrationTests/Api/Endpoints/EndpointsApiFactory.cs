using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared.Infrastructure;

namespace Identity.IntegrationTests.Api.Endpoints;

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
    // Hashing is slow on purpose (about 0.1 second), and nearly every test adds accounts with the same password. Signing in
    // still checks the password against this hash for real.
    private readonly ConcurrentDictionary<string, string> _hashes = new();

    /// <summary>Extra service changes a test class wants.</summary>
    public Action<IServiceCollection>? ConfigureServices { get; init; }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            // Since EF Core 9, AddDbContext keeps its setup in IDbContextOptionsConfiguration<T>. Removing only the
            // options would leave the placeholder UseNpgsql in place, so remove both.
            services.RemoveAll<DbContextOptions<IdentityDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<IdentityDbContext>>();
            services.AddDbContext<IdentityDbContext>((serviceProvider, options) => options
                .UseNpgsql(EndpointsFixture.ConnectionString, npgsql => npgsql.EnableRetryOnFailure())
                .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>()));

            ConfigureServices?.Invoke(services);
        });
    }

    /// <summary>
    /// Deletes every account. Their details, roles, refresh tokens and reset codes go with them, by cascade. The apps and
    /// their roles stay, because they come from the migrations.
    /// </summary>
    /// <returns>A task that completes when the rows are gone.</returns>
    public async Task ResetDatabaseAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await context.Database.ExecuteSqlRawAsync("DELETE FROM identity.\"User\"", CancellationToken.None);
    }

    /// <summary>Stores an account directly.</summary>
    /// <param name="username">The username; the email is "&lt;username&gt;@example.com".</param>
    /// <param name="password">The plain password; stored hashed.</param>
    /// <param name="roles">Their roles: the app's code and the role's name.</param>
    /// <returns>The new user's id.</returns>
    public async Task<Guid> SeedUserAsync(string username, string password, params (string AppCode, string RoleName)[] roles)
    {
        using IServiceScope scope = Services.CreateScope();
        IPasswordHasher hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        User user = User.Create(username, "Tester", $"{username}@example.com", username, _hashes.GetOrAdd(password, hasher.Hash)).Value;
        context.Users.Add(user);
        await GiveRolesAsync(context, user, roles);
        await context.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    /// <summary>Gives an account roles directly, the way a hub admin will.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="roles">The roles: the app's code and the role's name.</param>
    /// <returns>A task that completes when the roles are stored.</returns>
    public async Task GiveRolesAsync(Guid userId, params (string AppCode, string RoleName)[] roles)
    {
        using IServiceScope scope = Services.CreateScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        User user = await context.Users.Include(u => u.Roles).SingleAsync(u => u.Id == userId, CancellationToken.None);
        await GiveRolesAsync(context, user, roles);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Turns an account off with SQL, so nothing else happens: its sessions and codes stay as they are. A test can then show that
    /// being off is enough to refuse them.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <returns>A task that completes when it is off.</returns>
    public async Task TurnOffAsync(Guid userId)
    {
        using IServiceScope scope = Services.CreateScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await context.Database.ExecuteSqlAsync(
            $"UPDATE identity.\"User\" SET \"IsActive\" = false WHERE \"Id\" = {userId}", CancellationToken.None);
    }

    /// <summary>Reads from the database with the API's own context.</summary>
    /// <typeparam name="T">What is read.</typeparam>
    /// <param name="read">The query.</param>
    /// <returns>Its result.</returns>
    public async Task<T> ReadAsync<T>(Func<IdentityDbContext, Task<T>> read)
    {
        using IServiceScope scope = Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());
    }

    private static async Task GiveRolesAsync(IdentityDbContext context, User user, (string AppCode, string RoleName)[] roles)
    {
        foreach ((string appCode, string roleName) in roles)
        {
            user.GiveRole(await context.AppRoles.AsNoTracking().SingleAsync(r => r.AppCode == appCode && r.Name == roleName, CancellationToken.None));
        }
    }

    /// <summary>Signs in and returns the parsed response body.</summary>
    /// <param name="client">The client to use.</param>
    /// <param name="login">Email or username.</param>
    /// <param name="password">The password.</param>
    /// <returns>The access and refresh tokens.</returns>
    public static async Task<TestTokens> LoginAsync(HttpClient client, string login, string password)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/identity/auth/login", new { login, password });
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
