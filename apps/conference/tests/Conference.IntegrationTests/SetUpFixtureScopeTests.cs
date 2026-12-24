using System.Reflection;

namespace Conference.IntegrationTests;

/// <summary>
/// Guards where the container fixtures live. NUnit runs a <see cref="SetUpFixtureAttribute"/> class for every test in
/// its namespace and all namespaces below it, so one at the project root, or outside any namespace, would start a
/// container for the tests in <c>Infrastructure/</c>, which must run without Docker.
/// </summary>
public class SetUpFixtureScopeTests
{
    private static readonly string[] ExpectedNamespaces =
    [
        "Conference.IntegrationTests.Api.Endpoints",
        "Conference.IntegrationTests.Database",
    ];

    [Test]
    public void SetUpFixtures_LiveOnlyInTheContainerNamespaces()
    {
        // A fixture outside any namespace has a null Namespace; it becomes "" here, so it fails the comparison.
        string[] namespaces = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(type => type.IsDefined(typeof(SetUpFixtureAttribute), inherit: true))
            .Select(type => type.Namespace ?? string.Empty)
            .ToArray();

        Assert.That(namespaces, Is.EquivalentTo(ExpectedNamespaces));
    }
}
