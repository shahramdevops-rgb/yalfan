using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Its number in the store's addresses, taken from the sequence by the handler (ADR 0090).
        builder.HasIndex(x => x.Number).IsUnique();

        // Unique names, also in the database: the handler's check cannot see a duplicate saved
        // at the same moment.
        builder.OwnsNames(x => x.Names, "category_translations", Category.NameMaxLength, uniqueNames: true);
    }
}
