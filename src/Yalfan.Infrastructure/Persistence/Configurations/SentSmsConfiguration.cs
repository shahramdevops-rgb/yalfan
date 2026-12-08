using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class SentSmsConfiguration : IEntityTypeConfiguration<SentSms>
{
    public void Configure(EntityTypeBuilder<SentSms> builder)
    {
        // A message the provider took has no failure; one it did not take has a reason and no id.
        builder.ToTable("sent_sms", table => table.HasCheckConstraint(
            "ck_sent_sms_outcome",
            "(outcome = 'Accepted' AND failure IS NULL) "
            + "OR (outcome = 'Failed' AND failure IS NOT NULL AND provider_message_id IS NULL)"));

        // A record of its own, written on every login code, as the codes are (ADR 0044).
        builder.ExcludeFromAudit();
        builder.HasKey(sms => sms.Id);
        builder.Property(sms => sms.Id).ValueGeneratedNever();

        builder.Property(sms => sms.MobileNumber)
            .HasConversion(mobile => mobile.Value, value => MobileNumber.Create(value).Value)
            .HasMaxLength(11)
            .IsRequired();

        builder.Property(sms => sms.Kind).HasMaxLength(SentSms.MaxKindLength).IsRequired();
        builder.Property(sms => sms.Provider).HasMaxLength(SentSms.MaxProviderLength).IsRequired();
        builder.Property(sms => sms.Outcome).HasConversion<string>().HasMaxLength(10);
        builder.Property(sms => sms.ProviderMessageId).HasMaxLength(SentSms.MaxProviderMessageIdLength);
        builder.Property(sms => sms.Failure).HasMaxLength(SentSms.MaxFailureLength);

        // "What was sent to this number lately", when a code did not arrive.
        builder.HasIndex(sms => new { sms.MobileNumber, sms.SentAt });
    }
}
