using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="QuestionStatus"/> to <c>reference.QuestionStatus</c> and seeds it (FR-002).</summary>
internal sealed class QuestionStatusConfiguration : IEntityTypeConfiguration<QuestionStatus>
{
    public void Configure(EntityTypeBuilder<QuestionStatus> builder)
    {
        builder.ToTable("QuestionStatus", Schemas.Reference);
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Description).HasMaxLength(QuestionStatus.MaxDescriptionLength).IsRequired();
        builder.HasIndex(s => s.Description).IsUnique();
        builder.ConfigureAudit();

        // Anonymous objects, because the entity's setters are private.
        builder.HasData(
            Seed(QuestionStatusId.Waiting, "Waiting"),
            Seed(QuestionStatusId.InQueue, "In Queue"),
            Seed(QuestionStatusId.Done, "Done"),
            Seed(QuestionStatusId.Rejected, "Rejected"));
    }

    private static object Seed(QuestionStatusId id, string description) => new
    {
        Id = id,
        Description = description,
        CreatedBy = SystemIdentity.Id,
        CreatedDate = SeedData.SeedDate,
        UpdatedBy = SystemIdentity.Id,
        UpdatedDate = SeedData.SeedDate,
    };
}
