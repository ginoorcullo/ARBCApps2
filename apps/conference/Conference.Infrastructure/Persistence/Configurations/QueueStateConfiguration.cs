using Conference.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="QueueState"/> to <c>question.QueueState</c>: one seeded row (data-model.md, research R3).</summary>
internal sealed class QueueStateConfiguration : IEntityTypeConfiguration<QueueState>
{
    public void Configure(EntityTypeBuilder<QueueState> builder)
    {
        builder.ToTable("QueueState", Schemas.Question, table =>
        {
            table.HasCheckConstraint("CK_QueueState_Single", $"\"Id\" = {QueueState.SingletonId}");
            table.HasCheckConstraint("CK_QueueState_VersionNotNegative", "\"Version\" >= 0");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Version).IsRequired();
        builder.Property(s => s.IsDisplayLive).IsRequired();

        // PostgreSQL's xmin system column changes on every update. Every queue change updates this row, so of two
        // hosts changing the queue at the same moment, the second save gets a concurrency conflict (research R3).
        builder.Property<uint>("xmin").IsRowVersion();

        builder.ConfigureAudit();

        // An anonymous object, because the entity's setters are private.
        builder.HasData(new
        {
            Id = QueueState.SingletonId,
            Version = 0,
            IsDisplayLive = false,
            CreatedBy = SystemIdentity.Id,
            CreatedDate = SeedData.SeedDate,
            UpdatedBy = SystemIdentity.Id,
            UpdatedDate = SeedData.SeedDate,
        });
    }
}
