using Identity.Domain.Apps;

namespace Identity.UnitTests.Domain.Apps;

/// <summary>Apps come from migrations, so a wrong value is a mistake in the code and throws.</summary>
public class AppTests
{
    [TestCase("hub")]
    [TestCase("conference")]
    [TestCase("kids-2")]
    [TestCase("a")]
    [TestCase("abcdefghijklmnopqrstuvwxyz-123")]
    public void Constructor_TakesLowercaseLettersDigitsAndDashes(string code)
    {
        App app = new(code, "An app");

        Assert.Multiple(() =>
        {
            Assert.That(app.Code, Is.EqualTo(code));
            Assert.That(app.Name, Is.EqualTo("An app"));
            Assert.That(app.Version, Is.Zero);
            Assert.That(app.Roles, Is.Empty);
        });
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("Conference")]
    [TestCase("ask us")]
    [TestCase("ask_us")]
    [TestCase("ask.us")]
    [TestCase("señal")]
    [TestCase("abcdefghijklmnopqrstuvwxyz-1234")]
    public void Constructor_RefusesAnyOtherCode(string code) =>
        Assert.That(() => new App(code, "An app"), Throws.ArgumentException);

    [Test]
    public void Constructor_RefusesABlankOrLongName() =>
        Assert.Multiple(() =>
        {
            Assert.That(() => new App("hub", " "), Throws.ArgumentException);
            Assert.That(() => new App("hub", new string('a', 51)), Throws.InstanceOf<ArgumentException>());
        });

    [Test]
    public void AddRole_AddsItToTheApp()
    {
        App app = new("conference", "Conference Ask Us");

        AppRole role = app.AddRole("CoHost", "Co-Host");

        Assert.Multiple(() =>
        {
            Assert.That(role.AppCode, Is.EqualTo("conference"));
            Assert.That(role.Name, Is.EqualTo("CoHost"));
            Assert.That(role.DisplayName, Is.EqualTo("Co-Host"));
            Assert.That(app.Roles, Is.EqualTo(new[] { role }));
        });
    }

    [Test]
    public void AddRole_RefusesARoleTheAppHasOrAValueThatDoesntFit()
    {
        App app = new("conference", "Conference Ask Us");
        app.AddRole("Host", "Host");

        Assert.Multiple(() =>
        {
            Assert.That(() => app.AddRole("Host", "Host"), Throws.ArgumentException);
            Assert.That(() => app.AddRole(" ", "Name"), Throws.ArgumentException);
            Assert.That(() => app.AddRole(new string('a', 31), "Name"), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => app.AddRole("Name", " "), Throws.ArgumentException);
            Assert.That(() => app.AddRole("Name", new string('a', 51)), Throws.InstanceOf<ArgumentException>());
            Assert.That(app.Roles, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void FindRole_FindsOnlyAnExactName()
    {
        App app = new("conference", "Conference Ask Us");
        AppRole host = app.AddRole("Host", "Host");

        Assert.Multiple(() =>
        {
            Assert.That(app.FindRole("Host"), Is.SameAs(host));
            Assert.That(app.FindRole("host"), Is.Null);
            Assert.That(app.FindRole("Admin"), Is.Null);
        });
    }

    [Test]
    public void RaiseVersion_ChangesTheVersion()
    {
        App app = new(App.HubCode, "ARBC Apps Hub");

        app.RaiseVersion();

        Assert.That(app.Version, Is.EqualTo(1));
    }
}
