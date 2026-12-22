using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>A model's bags in the store, made by their photos (task 11.4i).</summary>
internal sealed class ProductPatternConfiguration : IEntityTypeConfiguration<ProductPattern>
{
    public void Configure(EntityTypeBuilder<ProductPattern> builder)
    {
        builder.ToTable(AuditedTables.ProductPatterns, table =>
            table.HasCheckConstraint("ck_product_patterns_number_positive", "number > 0"));
        builder.HasKey(pattern => pattern.Id);
        builder.Property(pattern => pattern.Id).ValueGeneratedNever();

        // Two bags made at the same moment cannot share a number: the second is refused, as for
        // production's bags (ADR 0016). It is also how a model's bags are read.
        builder.HasIndex(pattern => new { pattern.ProductId, pattern.Number }).IsUnique();

        // Restrict, as everywhere in the catalog: nothing it points at is ever deleted.
        builder.HasOne<Product>().WithMany().HasForeignKey(pattern => pattern.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Fabric>().WithMany().HasForeignKey(pattern => pattern.FabricId).OnDelete(DeleteBehavior.Restrict);
    }
}
