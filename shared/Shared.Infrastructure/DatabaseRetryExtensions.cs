using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Shared.Infrastructure;

/// <summary>The retry settings every API uses for its database on Neon.</summary>
public static class DatabaseRetryExtensions
{
    /// <summary>
    /// Tries again after a temporary failure: at most 5 times, and at most 10 seconds apart. Neon scales to zero, so the
    /// first connection after idle can fail while it wakes up.
    /// </summary>
    /// <remarks>
    /// With this on, EF Core refuses a transaction the code starts itself, unless it runs inside
    /// <c>Database.CreateExecutionStrategy().ExecuteAsync(...)</c>, which can repeat it as a whole.
    /// </remarks>
    /// <param name="npgsql">The PostgreSQL options, from <c>UseNpgsql(connectionString, npgsql => ...)</c>.</param>
    /// <returns>The same options, for chaining.</returns>
    public static NpgsqlDbContextOptionsBuilder EnableNeonRetry(this NpgsqlDbContextOptionsBuilder npgsql) =>
        npgsql.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorCodesToAdd: null);
}
