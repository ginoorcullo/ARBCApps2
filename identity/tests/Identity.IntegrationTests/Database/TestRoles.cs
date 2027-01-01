using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Database;

/// <summary>Gives roles in tests, with the roles that the migrations added.</summary>
internal static class TestRoles
{
    /// <summary>Gives a user a role that is in the database. The caller saves.</summary>
    /// <param name="context">The context the role is read from.</param>
    /// <param name="user">The user.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role; it must exist in that app.</param>
    /// <returns>A task that ends when the role is given.</returns>
    public static async Task GiveAsync(IdentityDbContext context, User user, string appCode, string roleName)
    {
        AppRole role = await context.AppRoles
            .AsNoTracking()
            .SingleAsync(r => r.AppCode == appCode && r.Name == roleName, CancellationToken.None);
        user.GiveRole(role);
    }
}
