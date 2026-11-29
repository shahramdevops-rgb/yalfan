using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// A work order's deliveries: each check of pieces brought back, and each reversal of a wrong
/// check (ADR 0035). The migration that creates the table adds a trigger that refuses an UPDATE,
/// a DELETE and a TRUNCATE, and a reversal that does not take back one standing check of the
/// same work order with its counts, because these rows are what a contractor is paid for.
/// </summary>
internal sealed class WorkOrderDeliveryConfiguration : IEntityTypeConfiguration<WorkOrderDelivery>
{
    public void Configure(EntityTypeBuilder<WorkOrderDelivery> builder)
    {
        // The Domain's rules on one row, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable(AuditedTables.WorkOrderDeliveries, table =>
        {
            table.HasCheckConstraint("ck_work_order_deliveries_counts_not_negative", "accepted >= 0 AND rework >= 0 AND rejected >= 0");
            table.HasCheckConstraint("ck_work_order_deliveries_counts_some", "accepted + rework + rejected > 0");
            table.HasCheckConstraint("ck_work_order_deliveries_number_positive", "number > 0");
            table.HasCheckConstraint("ck_work_order_deliveries_reason_on_reversal", "(reverses_id IS NULL) = (reason IS NULL)");
        });
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Id).ValueGeneratedNever();

        // Not unique, on purpose: nothing makes EF raise the work order's revision before it writes
        // these rows, so two deliveries at the same moment, both numbered from the same rows, could
        // make the second wait on a unique index and fail with a server error instead of the
        // revision's «changed meanwhile». The revision keeps the numbers apart (ADR 0035).
        builder.HasIndex(delivery => new { delivery.WorkOrderId, delivery.Number });

        builder.Property(delivery => delivery.RecordedAt);

        // Restrict: a check taken back must never disappear under its reversal; none is deleted.
        // Not unique either, for the same reason as the number; the trigger refuses a second
        // reversal of one check.
        builder.HasOne<WorkOrderDelivery>().WithMany().HasForeignKey(delivery => delivery.ReversesId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(delivery => delivery.Reason).HasMaxLength(WorkOrderDelivery.ReasonMaxLength);

        builder.Ignore(delivery => delivery.IsReversal);
        builder.Ignore(delivery => delivery.Counts);
    }
}
