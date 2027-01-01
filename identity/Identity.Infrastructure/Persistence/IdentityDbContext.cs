using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// The EF Core unit of work for identity's database: the apps of the hub, the accounts, and their sessions.
/// </summary>
/// <param name="options">The configured context options (provider, connection, interceptors).</param>
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    /// <summary>The apps people can have a role in.</summary>
    public DbSet<App> Apps => Set<App>();

    /// <summary>The roles that exist in each app.</summary>
    public DbSet<AppRole> AppRoles => Set<AppRole>();

    /// <summary>User accounts.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>Users' sign-in details (password hashes).</summary>
    public DbSet<UserDetails> UserDetails => Set<UserDetails>();

    /// <summary>Who has which role in which app.</summary>
    public DbSet<UserAppRole> UserAppRoles => Set<UserAppRole>();

    /// <summary>Issued refresh tokens (hashes only), grouped into sessions.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Issued password reset codes (hashes only).</summary>
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // "ks-level2" compares letters but not case, so "Ana" and "ana" are equal in unique indexes.
        modelBuilder.HasCollation(Collations.CaseInsensitive, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
    }
}
