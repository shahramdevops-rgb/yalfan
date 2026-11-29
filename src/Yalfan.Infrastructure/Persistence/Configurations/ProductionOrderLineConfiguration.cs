using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>One bag of a production order and its number of pieces (ADR 0034).</summary>
internal sealed class ProductionOrderLineConfiguration : IEntityTypeConfiguration<ProductionOrderLine>
{
    public void Configure(EntityTypeBuilder<ProductionOrderLine> builder)
    {
        builder.ToTable(AuditedTables.ProductionOrderLines, table =>
            table.HasCheckConstraint("ck_production_order_lines_quantity_positive", "quantity > 0"));
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedNever();

        // Restrict: a bag on an order must never disappear under it; bags are only switched off
        // (ADR 0023).
        builder.HasOne<Variant>().WithMany().HasForeignKey(line => line.VariantId).OnDelete(DeleteBehavior.Restrict);

        // A bag once per order, also in the database: its numbers belong on one line.
        builder.HasIndex("ProductionOrderId", nameof(ProductionOrderLine.VariantId)).IsUnique();
    }
}
