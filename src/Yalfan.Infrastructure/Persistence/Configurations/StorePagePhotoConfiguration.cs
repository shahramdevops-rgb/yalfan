using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The workshop's own photos on the store's first page (task 11.4h, ADR 0087). The nightly backup reads this
/// table's <c>id</c> and <c>removed_at</c> from its own dump (deploy/db/backup.sh), so renaming either
/// changes it too.
/// </summary>
internal sealed class StorePagePhotoConfiguration : IEntityTypeConfiguration<StorePagePhoto>
{
    public void Configure(EntityTypeBuilder<StorePagePhoto> builder)
    {
        builder.ToTable("store_page_photos", table =>
        {
            table.HasCheckConstraint("ck_store_page_photos_size_positive", "width > 0 AND height > 0");
            table.HasCheckConstraint("ck_store_page_photos_group_named", "(place = 'Group') = (category_id IS NOT NULL)");
        });
        builder.HasKey(photo => photo.Id);
        builder.Property(photo => photo.Id).ValueGeneratedNever();
        builder.Property(photo => photo.Place).HasConversion<string>().HasMaxLength(20);

        // One photo in use in a place, whoever puts two there at the same moment.
        builder.HasIndex(photo => new { photo.Place, photo.CategoryId })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .AreNullsDistinct(false);

        // Restrict, as everywhere in the catalog: nothing it points at is ever deleted.
        builder.HasOne<Category>().WithMany().HasForeignKey(photo => photo.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
