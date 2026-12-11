using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>The days the late messages ran, one row per workshop day (ADR 0057). Out of the audit, as <c>late_notices</c> is: the system writes it and no person changes it.</summary>
internal sealed class LateNoticeDayConfiguration : IEntityTypeConfiguration<LateNoticeDay>
{
    public void Configure(EntityTypeBuilder<LateNoticeDay> builder)
    {
        builder.ToTable("late_notice_days", table =>
            table.HasCheckConstraint("ck_late_notice_days_late_count", "late_count >= 0"));
        builder.ExcludeFromAudit();

        // The day is the key: a second run of the same day cannot be saved.
        builder.HasKey(run => run.Day);
        builder.Property(run => run.Day).ValueGeneratedNever();
    }
}
