using Identity.Application.Abstractions;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Hashes "pw" as "hashed:pw" and counts Verify calls (to check that every refused sign-in costs the same).</summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    /// <summary>How many times Verify was called.</summary>
    public int VerifyCount { get; private set; }

    /// <inheritdoc />
    public string Hash(string password) => $"hashed:{password}";

    /// <inheritdoc />
    public bool Verify(string hashedPassword, string providedPassword)
    {
        VerifyCount++;
        return hashedPassword == Hash(providedPassword);
    }
}
