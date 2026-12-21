using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>A model's photos per fabric and colour (ADR 0067); the files are not in the database.</summary>
internal sealed class ProductPhotoConfiguration : IEntityTypeConfiguration<ProductPhoto>
{
    public void Configure(EntityTypeBuilder<ProductPhoto> builder)
    {
        builder.ToTable(AuditedTables.ProductPhotos, table =>
            table.HasCheckConstraint("ck_product_photos_size_positive", "width > 0 AND height > 0"));
        builder.HasKey(photo => photo.Id);
        builder.Property(photo => photo.Id).ValueGeneratedNever();

        // Restrict, as everywhere in the catalog: nothing it points at is ever deleted.
        builder.HasOne<Product>().WithMany().HasForeignKey(photo => photo.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Fabric>().WithMany().HasForeignKey(photo => photo.FabricId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Colour>().WithMany().HasForeignKey(photo => photo.ColourId).OnDelete(DeleteBehavior.Restrict);

        // How they are read: a model's, or one fabric and colour of it. The position is not unique,
        // for the stages' reason (ADR 0022): a swap would fail half way.
        builder.HasIndex(photo => new { photo.ProductId, photo.FabricId, photo.ColourId });
    }
}
