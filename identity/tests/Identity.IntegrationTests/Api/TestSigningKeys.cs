using System.Security.Cryptography;

namespace Identity.IntegrationTests.Api;

/// <summary>The key pair that the API uses in tests. Made when the tests start, so no key is ever in a file.</summary>
internal static class TestSigningKeys
{
    static TestSigningKeys()
    {
        (Private, Public) = NewPair(2048);
    }

    /// <summary>The private key, as <c>Auth:SigningKey</c> wants it.</summary>
    public static string Private { get; }

    /// <summary>The public key, as <c>HubToken:PublicKeys</c> wants it.</summary>
    public static string Public { get; }

    /// <summary>Makes another pair.</summary>
    /// <param name="bits">The size of the key.</param>
    /// <returns>The pair, in the forms that the settings want.</returns>
    public static (string Private, string Public) NewPair(int bits)
    {
        using RSA rsa = RSA.Create(bits);
        return (Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()), Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()));
    }
}
