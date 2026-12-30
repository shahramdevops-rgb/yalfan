using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Sales;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The bags of an order, each at the price and by the names it was sold by (task 12.2, ADR 0100). The table's trigger refuses an
/// UPDATE, a DELETE and a TRUNCATE.
/// </summary>
internal sealed class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> builder)
    {
        builder.ToTable("sales_order_lines", table =>
        {
            table.HasCheckConstraint("ck_sales_order_lines_count", $"count BETWEEN 1 AND {SalesOrder.MaxOfOne}");
            table.HasCheckConstraint("ck_sales_order_lines_unit_price", "unit_price > 0 AND unit_price_currency = 'IRR'");
        });
        builder.HasKey(line => line.Id);
        builder.Property(line => line.Id).ValueGeneratedNever();

        // Restrict: a bag or a size sold never disappears from under the order; neither is ever deleted (ADR 0023, ADR 0070).
        builder.HasOne<ProductPattern>().WithMany().HasForeignKey(line => line.PatternId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductSize>().WithMany().HasForeignKey(line => line.SizeId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(line => line.ModelName).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(line => line.SizeName).HasMaxLength(ProductSize.NameMaxLength);
        builder.ComplexProperty(line => line.UnitPrice, money => MoneyMapping.Map(money, "unit_price", "unit_price_currency"));
        builder.Ignore(line => line.Amount);

        // A bag in a size once per order, its count on the one line. NULLS NOT DISTINCT, as for production's.
        builder.HasIndex("SalesOrderId", nameof(SalesOrderLine.PatternId), nameof(SalesOrderLine.SizeId)).IsUnique().AreNullsDistinct(false);
    }
}
