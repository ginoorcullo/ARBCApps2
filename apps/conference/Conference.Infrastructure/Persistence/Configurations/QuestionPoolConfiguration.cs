using Conference.Domain.Questions;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="QuestionPool"/> to <c>question.QuestionPool</c>.</summary>
internal sealed class QuestionPoolConfiguration : IEntityTypeConfiguration<QuestionPool>
{
    public void Configure(EntityTypeBuilder<QuestionPool> builder)
    {
        // The check constraints back up the domain rules, so even raw SQL can't store a blank question, a details
        // holder that isn't an object, or a church over 60 characters (feature 013, research R3).
        builder.ToTable("QuestionPool", Schemas.Question, table =>
        {
            table.HasCheckConstraint("CK_QuestionPool_QuestionNotBlank", "btrim(\"Question\") <> ''");
            table.HasCheckConstraint("CK_QuestionPool_OtherDetailsIsObject", "jsonb_typeof(\"OtherDetails\") = 'object'");
            table.HasCheckConstraint(
                "CK_QuestionPool_ChurchLength",
                $"char_length(coalesce(\"OtherDetails\" ->> 'Church', '')) <= {QuestionDetails.MaxChurchLength}");
        });

        builder.HasKey(q => q.Id);
        builder.Property(q => q.Question).HasMaxLength(QuestionPool.MaxQuestionLength).IsRequired();
        builder.Property(q => q.AskedBy).HasMaxLength(QuestionPool.MaxAskedByLength);

        // One jsonb holder for optional details (feature 013, research R1). Only Create sets it, so updates never
        // write it and keys a later version adds survive (R2).
        builder.ComplexProperty(q => q.OtherDetails, details => details.ToJson());

        builder.HasOne<QuestionStatus>().WithMany().HasForeignKey(q => q.QuestionStatusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(q => q.QuestionStatusId);

        // Restrict: queue history is kept, so a queued question can't be deleted (FR-021).
        builder.HasMany(q => q.QueueEntries).WithOne().HasForeignKey(e => e.QuestionPoolId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(q => q.QueueEntries).UsePropertyAccessMode(PropertyAccessMode.Field);

        // xmin changes on every update: when two hosts change the same question at once, the second save fails
        // with a concurrency conflict instead of silently overwriting the first (research R4).
        builder.Property<uint>("xmin").IsRowVersion();

        builder.ConfigureAudit();
    }
}
