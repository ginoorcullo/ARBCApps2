using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
using Shared.Infrastructure;

namespace Identity.Api;

/// <summary>
/// Builds the database context for the <c>dotnet ef</c> tools only. It reads the direct (non-pooled)
/// <c>ConnectionStrings:Migrations</c> setting, so that setting never reaches the running app.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    private const string NeedsSsl = "ConnectionStrings:Migrations must use SSL Mode=Require (or VerifyCA/VerifyFull).";

    private const string NotValid = "ConnectionStrings:Migrations is not a valid PostgreSQL connection string.";

    /// <summary>Creates the context used by <c>dotnet ef</c>.</summary>
    /// <param name="args">Arguments passed by the EF tools; unused.</param>
    /// <returns>A context on the Migrations connection, or with no connection when it isn't set.</returns>
    /// <exception cref="InvalidOperationException">The Migrations connection doesn't require SSL.</exception>
    public IdentityDbContext CreateDbContext(string[] args)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        string? connectionString = configuration.GetConnectionString("Migrations");
        DbContextOptionsBuilder<IdentityDbContext> options = new();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // No connection: `migrations add` and `migrations script` still work offline; `database update` fails clearly.
            options.UseNpgsql();
        }
        else
        {
            NpgsqlConnectionStringBuilder builder;
            try
            {
                builder = new NpgsqlConnectionStringBuilder(connectionString);
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException or KeyNotFoundException)
            {
                // The parser's message can echo part of the value (which holds the password), so it is not passed on.
                throw new InvalidOperationException(NotValid);
            }

            if (!DatabaseOptionsValidator.RequiresEncryption(builder))
            {
                throw new InvalidOperationException(NeedsSsl);
            }

            options.UseNpgsql(connectionString);
        }

        return new IdentityDbContext(options.Options);
    }
}
