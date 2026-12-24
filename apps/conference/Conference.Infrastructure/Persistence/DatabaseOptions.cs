using Microsoft.Extensions.Options;
using Npgsql;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// The running app's database settings, taken from <c>ConnectionStrings:Default</c>.
/// </summary>
public sealed class DatabaseOptions
{
    /// <summary>The pooled Neon connection string. Never logged or shown in messages.</summary>
    public string? ConnectionString { get; set; }
}

/// <summary>
/// Checks <see cref="DatabaseOptions"/> when the app starts: the setting must exist, parse, and require SSL
/// (FR-032, FR-033). Messages never contain the connection string, which holds the password (FR-034).
/// </summary>
public sealed class DatabaseOptionsValidator : IValidateOptions<DatabaseOptions>
{
    private const string NotSet =
        "ConnectionStrings:Default is not set. Set it with dotnet user-secrets (local) or the ConnectionStrings__Default environment variable (hosted).";

    private const string NotValid = "ConnectionStrings:Default is not a valid PostgreSQL connection string.";

    private const string NeedsSsl = "ConnectionStrings:Default must use SSL Mode=Require (or VerifyCA/VerifyFull).";

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DatabaseOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return ValidateOptionsResult.Fail(NotSet);
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(options.ConnectionString);
        }
        // Npgsql throws KeyNotFoundException for an unknown keyword, ArgumentException/FormatException for bad values.
        catch (Exception exception) when (exception is ArgumentException or FormatException or KeyNotFoundException)
        {
            // The parser's own message can echo part of the value, so it is deliberately not included.
            return ValidateOptionsResult.Fail(NotValid);
        }

        return RequiresEncryption(builder) ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(NeedsSsl);
    }

    /// <summary>
    /// Whether a connection string forces an encrypted connection. Npgsql's default (<c>Prefer</c>) falls back
    /// to plain text, so only <c>Require</c>, <c>VerifyCA</c> and <c>VerifyFull</c> count.
    /// </summary>
    /// <param name="builder">The parsed connection string.</param>
    /// <returns><see langword="true"/> when the connection can't be made unencrypted.</returns>
    public static bool RequiresEncryption(NpgsqlConnectionStringBuilder builder) =>
        builder.SslMode is SslMode.Require or SslMode.VerifyCA or SslMode.VerifyFull;
}
