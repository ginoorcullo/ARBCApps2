using Conference.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="QuestionQueue"/> to <c>question.QuestionQueue</c>. The database backs up the domain rules,
/// so invalid queue data is impossible even from raw SQL (SC-004).
/// </summary>
internal sealed class QuestionQueueConfiguration : IEntityTypeConfiguration<QuestionQueue>
{
    public void Configure(EntityTypeBuilder<QuestionQueue> builder)
    {
        // Active ⇔ has a positive priority (FR-016, FR-017).
        builder.ToTable("QuestionQueue", Schemas.Question, table => table.HasCheckConstraint(
            "CK_QuestionQueue_PriorityMatchesActive",
            "(\"IsActive\" AND \"Priority\" IS NOT NULL AND \"Priority\" > 0) OR (NOT \"IsActive\" AND \"Priority\" IS NULL)"));

        builder.HasKey(e => e.Id);

        // No HasDefaultValue(true): EF would skip sending `false` (the CLR default), and the database would then
        // store true. The domain sets true on new entries instead (FR-015).
        builder.Property(e => e.IsActive).IsRequired();

        // Partial unique index: only active entries must be unique; inactive history may repeat (FR-017, FR-018).
        builder.HasIndex(e => e.QuestionPoolId)
            .IsUnique()
            .HasFilter("\"IsActive\"")
            .HasDatabaseName("IX_QuestionQueue_QuestionPoolId_Active");

        // Active priorities (queue positions) are kept unique by the exclusion constraint
        // EX_QuestionQueue_Priority_Active, DEFERRABLE INITIALLY DEFERRED, so positions can shift inside one save.
        // EF Core can't model exclusion constraints, so the AddQueueState migration adds it with raw SQL (feature 005,
        // research R2). It replaces the unique index IX_QuestionQueue_Priority_Active, which was checked row by row.

        builder.ConfigureAudit();
    }
}
