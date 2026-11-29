using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// A work order's deliveries: each check of pieces brought back, each reversal of a wrong check
/// (ADR 0035), and each take-back of pieces moved to another work order or of a cancelled work
/// order (ADR 0036). The table's trigger refuses an UPDATE, a DELETE and a TRUNCATE; a reversal
/// that does not take back one standing check of the same work order with its counts; a move to a
/// work order that is not of the same order and part, to another contractor, with exactly the
/// pieces taken back; and any row after a cancellation. These rows are what a contractor is paid
/// for, and where each piece is.
/// </summary>
internal sealed class WorkOrderDeliveryConfiguration : IEntityTypeConfiguration<WorkOrderDelivery>
{
    public void Configure(EntityTypeBuilder<WorkOrderDelivery> builder)
    {
        // The Domain's rules on one row, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable(AuditedTables.WorkOrderDeliveries, table =>
        {
            table.HasCheckConstraint(
                "ck_work_order_deliveries_counts_not_negative", "accepted >= 0 AND rework >= 0 AND rejected >= 0 AND taken_back >= 0");
            table.HasCheckConstraint("ck_work_order_deliveries_counts_some", "accepted + rework + rejected + taken_back > 0");
            table.HasCheckConstraint("ck_work_order_deliveries_number_positive", "number > 0");

            // Pieces taken back are not checked and never reversed (ADR 0036): no count of a check
            // beside them, and no row taken back by them.
            table.HasCheckConstraint(
                "ck_work_order_deliveries_taken_back_alone",
                "taken_back = 0 OR (accepted = 0 AND rework = 0 AND rejected = 0 AND reverses_id IS NULL)");
            table.HasCheckConstraint("ck_work_order_deliveries_moved_on_take_back", "moved_to_work_order_id IS NULL OR taken_back > 0");

            // A reason exactly on a reversal and on a cancellation: a take-back that gave the pieces to no one.
            table.HasCheckConstraint(
                "ck_work_order_deliveries_reason",
                "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR (taken_back > 0 AND moved_to_work_order_id IS NULL))");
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

        // Restrict: the work order the pieces were moved to is never deleted either. Also the
        // principal of this row, so EF writes the new work order before the row that names it.
        builder.HasOne<WorkOrder>().WithMany().HasForeignKey(delivery => delivery.MovedToWorkOrderId).OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(delivery => delivery.IsReversal);
        builder.Ignore(delivery => delivery.IsTakeBack);
        builder.Ignore(delivery => delivery.Kind);
        builder.Ignore(delivery => delivery.Counts);
    }
}
