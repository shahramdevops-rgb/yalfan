using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Notifications;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// One on/off switch per group of messages (ADR 0055). Audited, unlike <c>sent_sms</c>: a person
/// turns it, and the owner's page says who turned a group off and when. The rows are inserted by
/// the migration that adds each group, not here, the same way as the stages.
/// </summary>
internal sealed class SmsSwitchConfiguration : IEntityTypeConfiguration<SmsSwitch>
{
    public void Configure(EntityTypeBuilder<SmsSwitch> builder)
    {
        builder.ToTable(AuditedTables.SmsSwitches);
        builder.HasKey(sms => sms.Group);
        builder.Property(sms => sms.Group).HasMaxLength(SmsSwitch.MaxGroupLength).ValueGeneratedNever();
        builder.Property(sms => sms.IsOn);
    }
}
