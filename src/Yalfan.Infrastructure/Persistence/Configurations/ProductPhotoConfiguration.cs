using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>The photos of a model's bags in the store (ADR 0067, task 11.4i); the files are not in the database.</summary>
internal sealed class ProductPhotoConfiguration : IEntityTypeConfiguration<ProductPhoto>
{
    public void Configure(EntityTypeBuilder<ProductPhoto> builder)
    {
        builder.ToTable(AuditedTables.ProductPhotos, table =>
            table.HasCheckConstraint("ck_product_photos_size_positive", "width > 0 AND height > 0"));
        builder.HasKey(photo => photo.Id);
        builder.Property(photo => photo.Id).ValueGeneratedNever();

        // The colours guessed from it, by their names ("Yellow"), so the list's order is never part of
        // what is stored: a text array, read whole with the photo.
        builder.PrimitiveCollection(photo => photo.Colours)
            .ElementType(colour => colour.HasConversion<string>())
            .IsRequired();

        // Restrict, as everywhere in the catalog: nothing it points at is ever deleted.
        builder.HasOne<Product>().WithMany().HasForeignKey(photo => photo.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductPattern>().WithMany().HasForeignKey(photo => photo.PatternId).OnDelete(DeleteBehavior.Restrict);

        // How they are read: a model's, or one bag's. The position is not unique, for the stages'
        // reason (ADR 0022): a swap would fail half way.
        builder.HasIndex(photo => photo.ProductId);
        builder.HasIndex(photo => photo.PatternId);
    }
}
