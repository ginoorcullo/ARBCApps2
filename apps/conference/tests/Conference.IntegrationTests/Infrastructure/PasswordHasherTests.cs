using Conference.Infrastructure.Security;

namespace Conference.IntegrationTests.Infrastructure;

/// <summary>Only a one-way hash is ever stored (FR-009). No database needed.</summary>
public class PasswordHasherTests
{
    private const string Password = "Pa$$w0rd";
    private readonly AspNetPasswordHasher _hasher = new();

    [Test]
    public void Hash_DoesNotContainThePassword()
    {
        string hash = _hasher.Hash(Password);

        Assert.That(hash, Does.Not.Contain(Password));
    }

    [Test]
    public void Verify_AcceptsCorrectAndRejectsWrongPassword()
    {
        string hash = _hasher.Hash(Password);

        Assert.Multiple(() =>
        {
            Assert.That(_hasher.Verify(hash, Password), Is.True);
            Assert.That(_hasher.Verify(hash, "wrong"), Is.False);
        });
    }

    [Test]
    public void Hash_SamePasswordTwice_Differs()
    {
        string first = _hasher.Hash(Password);
        string second = _hasher.Hash(Password);

        Assert.That(second, Is.Not.EqualTo(first), "Each hash should use a random salt.");
    }
}
