using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class SentSmsConfiguration : IEntityTypeConfiguration<SentSms>
{
    public void Configure(EntityTypeBuilder<SentSms> builder)
    {
        builder.ToTable("sent_sms", table =>
        {
            // A queued message is not sent yet and waits for its next try; one the provider took
            // has no failure and no next try; one not sent has a reason, no id and no delivery.
            table.HasCheckConstraint(
                "ck_sent_sms_outcome",
                "(outcome = 'Queued' AND sent_at IS NULL AND provider_message_id IS NULL AND next_attempt_at IS NOT NULL "
                + "AND delivery IS NULL) "
                + "OR (outcome = 'Accepted' AND sent_at IS NOT NULL AND provider IS NOT NULL AND failure IS NULL "
                + "AND next_attempt_at IS NULL) "
                + "OR (outcome = 'Failed' AND sent_at IS NOT NULL AND failure IS NOT NULL AND provider_message_id IS NULL "
                + "AND next_attempt_at IS NULL AND delivery IS NULL)");

            // A queued business message has its values and its local id; a login code has
            // neither, so its code is in no column (ADR 0044, ADR 0054).
            table.HasCheckConstraint("ck_sent_sms_values", "(local_id IS NULL) = (\"values\" IS NULL)");
        });

        // Its own record, written by the system and never by a person: the provider's answers
        // and the deliveries are not changes anyone made (ADR 0013 as amended by ADR 0054).
        builder.ExcludeFromAudit();
        builder.HasKey(sms => sms.Id);
        builder.Property(sms => sms.Id).ValueGeneratedNever();

        builder.Property(sms => sms.MobileNumber)
            .HasConversion(mobile => mobile.Value, value => MobileNumber.Create(value).Value)
            .HasMaxLength(11)
            .IsRequired();

        builder.Property(sms => sms.Kind).HasMaxLength(SentSms.MaxKindLength).IsRequired();
        builder.Property(sms => sms.Provider).HasMaxLength(SentSms.MaxProviderLength);
        builder.Property(sms => sms.Outcome).HasConversion<string>().HasMaxLength(10);
        builder.Property(sms => sms.ProviderMessageId).HasMaxLength(SentSms.MaxProviderMessageIdLength);
        builder.Property(sms => sms.Failure).HasMaxLength(SentSms.MaxFailureLength);
        builder.Property(sms => sms.Delivery).HasConversion<string>().HasMaxLength(15);
        builder.Property(sms => sms.DeliveryCode).HasMaxLength(SentSms.MaxDeliveryCodeLength);

        // The values a queued message is worded from, as a JSON object of strings. Never changed
        // once queued, so the comparer only needs to tell two sets of values apart.
        builder.Property(sms => sms.Values)
            .HasConversion(
                values => JsonSerializer.Serialize(values, (JsonSerializerOptions?)null),
                json => (IReadOnlyDictionary<string, string>)JsonSerializer.Deserialize<Dictionary<string, string>>(json, (JsonSerializerOptions?)null)!,
                new ValueComparer<IReadOnlyDictionary<string, string>?>(
                    (left, right) => left == null ? right == null : right != null && left.Count == right.Count && !left.Except(right).Any(),
                    values => values == null ? 0 : values.Count,
                    values => values == null ? null : new Dictionary<string, string>(values)))
            .HasColumnType("jsonb");

        // "What was sent to this number lately", when a code did not arrive.
        builder.HasIndex(sms => new { sms.MobileNumber, sms.QueuedAt });

        // The owner's list of messages, the newest first a page at a time (ADR 0055).
        builder.HasIndex(sms => sms.QueuedAt);

        // The queue's round: the messages due, and the ones on their way to ask about.
        builder.HasIndex(sms => sms.NextAttemptAt).HasFilter("outcome = 'Queued'");
        builder.HasIndex(sms => sms.SentAt).HasFilter("outcome = 'Accepted' AND (delivery IS NULL OR delivery = 'Pending')");

        // One local id is one message to the provider: it would drop a second message with it.
        builder.HasIndex(sms => sms.LocalId).IsUnique();
    }
}
