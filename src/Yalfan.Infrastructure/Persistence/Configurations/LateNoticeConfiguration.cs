using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Notifications;
using Yalfan.Domain.Production;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The work orders the day's run of the late messages found late, one row per work order (ADR
/// 0057). Out of the audit, like <c>sent_sms</c> (ADR 0054 point 11): the system writes it and no
/// person changes it, and each row is itself the record of when a work order was found late and
/// whether its contractor was told.
/// </summary>
internal sealed class LateNoticeConfiguration : IEntityTypeConfiguration<LateNotice>
{
    public void Configure(EntityTypeBuilder<LateNotice> builder)
    {
        builder.ToTable("late_notices");
        builder.ExcludeFromAudit();

        // The work order's id is the key: a second row for it, and so a second message, cannot be saved.
        builder.HasKey(notice => notice.WorkOrderId);
        builder.Property(notice => notice.WorkOrderId).ValueGeneratedNever();
        builder.HasOne<WorkOrder>().WithMany().HasForeignKey(notice => notice.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
