using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>The pieces of one size of a production order (ADR 0080).</summary>
internal sealed class ProductionOrderLineConfiguration : IEntityTypeConfiguration<ProductionOrderLine>
{
    public void Configure(EntityTypeBuilder<ProductionOrderLine> builder)
    {
        builder.ToTable(AuditedTables.ProductionOrderLines, table =>
            table.HasCheckConstraint("ck_production_order_lines_quantity_positive", "quantity > 0"));
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedNever();

        // Restrict: a size on an order must never disappear under it; sizes are never deleted (ADR 0023).
        builder.HasOne<ProductSize>().WithMany().HasForeignKey(line => line.SizeId).OnDelete(DeleteBehavior.Restrict);

        // A size once per order, also in the database: its numbers belong on one line. NULLS NOT
        // DISTINCT, so two lines with no size also count as the same.
        builder.HasIndex("ProductionOrderId", nameof(ProductionOrderLine.SizeId)).IsUnique().AreNullsDistinct(false);
    }
}
