using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Common;
using Yalfan.Domain.Parties;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// Work orders (ADR 0003). What a work order was issued with never changes: the migration that
/// creates the table adds a trigger that refuses an UPDATE of those columns, and any DELETE or
/// TRUNCATE, so the copied rate cannot be overwritten even by a bug or a hand-written query.
/// </summary>
internal sealed class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        // The Domain's rules, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable(AuditedTables.WorkOrders, table =>
        {
            table.HasCheckConstraint("ck_work_orders_quantity_positive", "quantity > 0");
            table.HasCheckConstraint("ck_work_orders_rate_positive", "rate > 0");
            table.HasCheckConstraint("ck_work_orders_model_rate_positive", "model_rate > 0");
            table.HasCheckConstraint("ck_work_orders_revision_positive", "revision > 0");
        });
        builder.HasKey(workOrder => workOrder.Id);
        builder.Property(workOrder => workOrder.Id).ValueGeneratedNever();

        // The number people read; taken from the sequence by the handler.
        builder.HasIndex(workOrder => workOrder.Number).IsUnique();

        // Restrict: an order, a part or a contractor with work orders must never disappear under
        // them; none of them is deleted (an order is closed, the others switched off).
        builder.HasOne<ProductionOrder>().WithMany().HasForeignKey(workOrder => workOrder.ProductionOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductPart>().WithMany().HasForeignKey(workOrder => workOrder.PartId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Contractor>().WithMany().HasForeignKey(workOrder => workOrder.ContractorId).OnDelete(DeleteBehavior.Restrict);

        // The pieces left of a part on an order are counted from its work orders by these two.
        builder.HasIndex(workOrder => new { workOrder.ProductionOrderId, workOrder.PartId });

        // Two amounts of money (ADR 0002, point 8), each a bigint of Rial and its currency code.
        builder.ComplexProperty(workOrder => workOrder.Rate, money => MapMoney(money, "rate"));
        builder.ComplexProperty(workOrder => workOrder.ModelRate, money => MapMoney(money, "model_rate"));

        builder.Property(workOrder => workOrder.IssuedAt);

        // A calendar day with no time: PostgreSQL date (ADR 0005).
        builder.Property(workOrder => workOrder.DueOn);

        // The work order's own version (ADR 0034 point 14), raised by its later changes (2.3).
        builder.Property(workOrder => workOrder.Revision).IsConcurrencyToken();

        builder.Ignore(workOrder => workOrder.HasOtherRate);
        builder.Ignore(workOrder => workOrder.Accepted);
        builder.Ignore(workOrder => workOrder.Rejected);
        builder.Ignore(workOrder => workOrder.Outstanding);
        builder.Ignore(workOrder => workOrder.ReworkOutstanding);
        builder.Ignore(workOrder => workOrder.TakenBack);
        builder.Ignore(workOrder => workOrder.Given);
        builder.Ignore(workOrder => workOrder.IsCancelled);

        // What came back, as rows added to the work order and never changed (ADR 0035). Restrict:
        // a work order is never deleted, and its deliveries are what its contractor is paid for.
        builder.HasMany(workOrder => workOrder.Deliveries)
            .WithOne()
            .HasForeignKey(delivery => delivery.WorkOrderId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(workOrder => workOrder.Deliveries).HasField("_deliveries").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void MapMoney(ComplexPropertyBuilder<Money> money, string column)
    {
        money.Property(m => m.Amount).HasColumnName(column);
        money.Property(m => m.Currency)
            .HasConversion(currency => currency.Code, code => Currency.FromCode(code).Value)
            .HasColumnName($"{column}_currency")
            .HasMaxLength(3);
    }
}
