using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>Production orders and their lines, one per bag (ADR 0034).</summary>
internal sealed class ProductionOrderConfiguration : IEntityTypeConfiguration<ProductionOrder>
{
    public void Configure(EntityTypeBuilder<ProductionOrder> builder)
    {
        // The Domain's rules, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable(AuditedTables.ProductionOrders, table =>
        {
            table.HasCheckConstraint("ck_production_orders_closed_at_when_closed", "(status = 'Closed') = (closed_at IS NOT NULL)");
            table.HasCheckConstraint("ck_production_orders_revision_positive", "revision > 0");

            // The counts typed from the floor (ADR 0042): null while not typed, never below zero.
            table.HasCheckConstraint("ck_production_orders_cut_count_not_negative", "cut_count >= 0");
            table.HasCheckConstraint("ck_production_orders_ready_count_not_negative", "ready_count >= 0");
        });
        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id).ValueGeneratedNever();

        // The number people read; taken from the sequence by the handler.
        builder.HasIndex(order => order.Number).IsUnique();

        // Restrict: a model with orders must never disappear under them; models are only
        // deactivated (ADR 0023).
        builder.HasOne<Product>().WithMany().HasForeignKey(order => order.ProductId).OnDelete(DeleteBehavior.Restrict);

        // Stored by name ("Open"), as a part's side is, so a query and the audit read it.
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(10);

        // A calendar day with no time: PostgreSQL date (ADR 0005).
        builder.Property(order => order.DueOn);

        // The order's own version (ADR 0034): the UPDATE names the revision the order was loaded
        // with, so a second save from the same old copy changes no row and is refused. Every
        // change raises it, a change of the lines alone too. The audit leaves it out, as it does
        // every concurrency token: it means nothing to a reader.
        builder.Property(order => order.Revision).IsConcurrencyToken();

        // Cascade only for the lines a change takes off an open order, which EF deletes as
        // orphans; an order itself is never deleted, it is closed.
        builder.HasMany(order => order.Lines).WithOne().HasForeignKey("ProductionOrderId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(order => order.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
