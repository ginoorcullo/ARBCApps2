using Conference.Application.Abstractions;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Predictable secrets: "secret-1", "secret-2", …, hashed as "hash:&lt;value&gt;".</summary>
public sealed class FakeSecretGenerator : ISecretGenerator
{
    private int _count;

    /// <inheritdoc />
    public GeneratedSecret Create()
    {
        _count++;
        string value = $"secret-{_count}";
        return new GeneratedSecret(value, Hash(value));
    }

    /// <inheritdoc />
    public string Hash(string value) => $"hash:{value}";
}
