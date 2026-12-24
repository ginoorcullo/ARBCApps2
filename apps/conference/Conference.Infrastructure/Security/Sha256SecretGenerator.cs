using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Conference.Application.Abstractions;

namespace Conference.Infrastructure.Security;

/// <summary>
/// <see cref="ISecretGenerator"/> using 32 random bytes (Base64Url, 43 characters) and a SHA-256 hex hash.
/// A fast hash is enough because the secret has 256 bits of randomness: there is nothing to guess (research R5).
/// </summary>
public sealed class Sha256SecretGenerator : ISecretGenerator
{
    private const int SecretBytes = 32;

    /// <inheritdoc />
    public GeneratedSecret Create()
    {
        string value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes));
        return new GeneratedSecret(value, Hash(value));
    }

    /// <inheritdoc />
    public string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
