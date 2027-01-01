using Identity.Application.People.ListPeople;

namespace Identity.UnitTests.Application.People;

/// <summary>The role is required, so nobody gets everyone in the app by leaving it out.</summary>
public class ListPeopleQueryValidatorTests
{
    private static string[] InvalidFields(string appCode, string role) =>
        new ListPeopleQueryValidator()
            .Validate(new ListPeopleQuery(appCode, role))
            .Errors.Select(error => error.PropertyName)
            .ToArray();

    [Test]
    public void AppAndRole_Pass() => Assert.That(InvalidFields("conference", "Speaker"), Is.Empty);

    [Test]
    public void WithoutARole_IsRefused() => Assert.That(InvalidFields("conference", ""), Is.EqualTo(new[] { "Role" }));

    [Test]
    public void BlankApp_IsRefused() => Assert.That(InvalidFields(" ", "Speaker"), Is.EqualTo(new[] { "AppCode" }));
}
