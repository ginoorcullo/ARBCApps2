using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="UserDetails"/> to <c>identity.UserDetails</c>; its key is the user's id.</summary>
internal sealed class UserDetailsConfiguration : IEntityTypeConfiguration<UserDetails>
{
    public void Configure(EntityTypeBuilder<UserDetails> builder)
    {
        builder.ToTable("UserDetails", Schemas.Identity);
        builder.HasKey(d => d.UserId);
        builder.Property(d => d.Password).HasColumnType("text").IsRequired();
        builder.ConfigureAudit();
    }
}
