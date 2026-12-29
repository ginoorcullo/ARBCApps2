using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="UserDetails"/> to <c>users.UserDetails</c>; its key is the user's id.</summary>
internal sealed class UserDetailsConfiguration : IEntityTypeConfiguration<UserDetails>
{
    public void Configure(EntityTypeBuilder<UserDetails> builder)
    {
        builder.ToTable("UserDetails", Schemas.Users);
        builder.HasKey(d => d.UserId);
        builder.Property(d => d.Password).HasColumnType("text").IsRequired();
        builder.ConfigureAudit();
    }
}
