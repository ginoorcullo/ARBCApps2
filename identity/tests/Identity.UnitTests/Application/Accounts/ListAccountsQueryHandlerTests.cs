using Identity.Application.Accounts;
using Identity.Application.Accounts.ListAccounts;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>The list has every account, also the ones that are off. The order is tested on a real database.</summary>
public class ListAccountsQueryHandlerTests
{
    [Test]
    public async Task ReturnsEveryAccount_WithItsRolesAndWhetherItIsOn()
    {
        AuthTestContext context = new();
        User ana = context.AddUser();
        User ben = context.AddUser("ben", conferenceRole: null).TurnedOff();

        Result<IReadOnlyList<AccountDto>> result =
            await new ListAccountsQueryHandler(context.AccountQueries).Handle(new ListAccountsQuery(), CancellationToken.None);

        AccountDto anaDto = result.Value.Single(account => account.Id == ana.Id);
        AccountDto benDto = result.Value.Single(account => account.Id == ben.Id);
        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Has.Count.EqualTo(2));
            Assert.That(anaDto.IsActive, Is.True);
            Assert.That(anaDto.Roles, Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host" }));
            Assert.That(benDto.IsActive, Is.False);
            Assert.That(benDto.Roles, Is.Empty);
        });
    }
}
