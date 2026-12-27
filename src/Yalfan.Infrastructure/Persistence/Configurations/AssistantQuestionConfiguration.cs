using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Assistant;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The questions that reached the assistant's model (ADR 0092). Out of the audit: an audit entry names who saved and
/// keeps the text for good, and these are kept without a name and for <see cref="AssistantQuestion.KeptFor"/>.
/// </summary>
internal sealed class AssistantQuestionConfiguration : IEntityTypeConfiguration<AssistantQuestion>
{
    public void Configure(EntityTypeBuilder<AssistantQuestion> builder)
    {
        builder.ToTable("assistant_questions", table => table.HasCheckConstraint(
            "ck_assistant_questions_outcome",
            "(outcome = 'Answered' AND cardinality(pieces) > 0 AND failure IS NULL) "
            + "OR (outcome = 'NotInHowTo' AND cardinality(pieces) = 0 AND answer IS NULL AND failure IS NULL) "
            + "OR (outcome = 'Failed' AND cardinality(pieces) = 0 AND answer IS NULL AND failure IS NOT NULL)"));
        builder.ExcludeFromAudit();
        builder.HasKey(question => question.Id);
        builder.Property(question => question.Id).ValueGeneratedNever();

        builder.Property(question => question.Question).HasMaxLength(AssistantQuestion.QuestionMaxLength).IsRequired();
        builder.Property(question => question.Outcome).HasConversion<string>().HasMaxLength(12);
        builder.PrimitiveCollection(question => question.Pieces).IsRequired();
        builder.Property(question => question.Answer).HasMaxLength(AssistantQuestion.AnswerMaxLength);
        builder.Property(question => question.Failure).HasMaxLength(AssistantQuestion.FailureMaxLength);
        builder.Property(question => question.Model).HasMaxLength(AssistantQuestion.ModelMaxLength).IsRequired();

        // The day's count before each question, and the day's forgetting.
        builder.HasIndex(question => question.AskedAt);
    }
}
