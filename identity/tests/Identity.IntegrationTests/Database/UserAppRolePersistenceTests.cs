using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Database;

/// <summary>The database itself allows at most one role per person and app, and only a role that the app has.</summary>
public class UserAppRolePersistenceTests : DatabaseTestBase
{
    private async Task<User> SaveUserAsync(params (string AppCode, string RoleName)[] roles)
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;
        IdentityDbContext context = NewContext();
        foreach ((string appCode, string roleName) in roles)
        {
            await TestRoles.GiveAsync(context, user, appCode, roleName);
        }

        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    private async Task<List<(string AppCode, string RoleName)>> StoredRolesAsync(Guid userId) =>
        (await NewContext().UserAppRoles.Where(r => r.UserId == userId).ToListAsync(CancellationToken.None))
        .Select(r => (r.AppCode, r.RoleName))
        .ToList();

    private static string InsertRole(Guid userId, string appCode, string roleName) =>
        $"""
        INSERT INTO "identity"."UserAppRole" ("UserId", "AppCode", "RoleName", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
        VALUES ('{userId}', '{appCode}', '{roleName}',
                '00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now())
        """;

    [Test]
    public async Task RolesOfANewUser_ReadBack()
    {
        User user = await SaveUserAsync(("conference", "Host"), ("hub", "Admin"));

        Assert.That(await StoredRolesAsync(user.Id), Is.EquivalentTo(new[] { ("conference", "Host"), ("hub", "Admin") }));
    }

    [Test]
    public async Task ARoleInAnotherApp_IsAddedToAnExistingUser()
    {
        User user = await SaveUserAsync(("conference", "Host"));

        IdentityDbContext context = NewContext();
        User loaded = (await new UserRepository(context).GetByIdAsync(user.Id, CancellationToken.None))!;
        await TestRoles.GiveAsync(context, loaded, "hub", "Admin");
        await context.SaveChangesAsync(CancellationToken.None);

        Assert.That(await StoredRolesAsync(user.Id), Is.EquivalentTo(new[] { ("conference", "Host"), ("hub", "Admin") }));
    }

    [Test]
    public async Task ASecondRoleInOneApp_ReplacesTheFirst()
    {
        User user = await SaveUserAsync(("conference", "Host"));

        IdentityDbContext context = NewContext();
        User loaded = (await new UserRepository(context).GetByIdAsync(user.Id, CancellationToken.None))!;
        await TestRoles.GiveAsync(context, loaded, "conference", "Speaker");
        await context.SaveChangesAsync(CancellationToken.None);

        Assert.That(await StoredRolesAsync(user.Id), Is.EqualTo(new[] { ("conference", "Speaker") }));
    }

    [Test]
    public async Task ASecondRowForOneApp_IsRefusedByTheDatabase()
    {
        User user = await SaveUserAsync(("conference", "Host"));

        await AssertSqlFailsAsync(InsertRole(user.Id, "conference", "Speaker"), "23505", CancellationToken.None);
    }

    [TestCase("hub", "Host")]
    [TestCase("conference", "Boss")]
    [TestCase("hymns", "Admin")]
    public async Task ARoleTheAppDoesntHave_IsRefusedByTheDatabase(string appCode, string roleName)
    {
        User user = await SaveUserAsync();

        await AssertSqlFailsAsync(InsertRole(user.Id, appCode, roleName), "23503", CancellationToken.None);
    }

    [Test]
    public async Task ARoleSomeoneHas_CannotBeDeleted()
    {
        await SaveUserAsync(("conference", "Host"));

        await AssertSqlFailsAsync(
            """DELETE FROM "identity"."AppRole" WHERE "AppCode" = 'conference' AND "Name" = 'Host'""",
            "23503",
            CancellationToken.None);
    }

    [Test]
    public async Task DeletingTheUser_DeletesTheirRoles()
    {
        User user = await SaveUserAsync(("conference", "Host"));

        await ExecuteAsync($"DELETE FROM identity.\"User\" WHERE \"Id\" = '{user.Id}'", CancellationToken.None);

        Assert.That(await StoredRolesAsync(user.Id), Is.Empty);
    }
}
