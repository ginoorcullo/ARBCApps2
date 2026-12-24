using Conference.Application.Abstractions;
using Conference.Infrastructure.Security;

namespace Conference.IntegrationTests.Infrastructure;

public class Sha256SecretGeneratorTests
{
    private readonly Sha256SecretGenerator _generator = new();

    [Test]
    public void Create_Returns43UrlSafeCharacters()
    {
        GeneratedSecret secret = _generator.Create();

        Assert.Multiple(() =>
        {
            Assert.That(secret.Value, Has.Length.EqualTo(43));
            Assert.That(secret.Value, Does.Match("^[A-Za-z0-9_-]+$"));
        });
    }

    [Test]
    public void Create_TwoCallsDiffer()
    {
        string first = _generator.Create().Value;
        string second = _generator.Create().Value;

        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void Hash_Is64LowercaseHexAndStable()
    {
        string hash = _generator.Hash("some-secret");

        Assert.Multiple(() =>
        {
            Assert.That(hash, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(_generator.Hash("some-secret"), Is.EqualTo(hash));
        });
    }

    [Test]
    public void Create_HashMatchesHashOfValue()
    {
        GeneratedSecret secret = _generator.Create();

        Assert.That(secret.Hash, Is.EqualTo(_generator.Hash(secret.Value)));
    }
}
