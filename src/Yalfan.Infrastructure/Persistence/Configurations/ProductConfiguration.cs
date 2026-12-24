using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable(AuditedTables.Products, table =>
        {
            table.HasCheckConstraint(
                "ck_products_price", "(price IS NULL) = (price_currency IS NULL) AND (price IS NULL OR (price > 0 AND price_currency = 'IRR'))");
            BagMeasuresMapping.Check(table, "ck_products_measures");
        });
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id).ValueGeneratedNever();

        // The number people read; taken from the sequence by the handler (ADR 0016).
        builder.HasIndex(product => product.Number).IsUnique();

        // The store's price (ADR 0079), both columns empty until it is typed.
        builder.ComplexProperty(product => product.Price, money => MoneyMapping.Map(money!, "price", "price_currency"));
        builder.ComplexProperty(product => product.Measures, BagMeasuresMapping.Map);

        // Restrict everywhere in the catalog: nothing here is deleted, and a delete must never
        // cascade into the models that work orders and stock will point at.
        builder.HasOne<Category>().WithMany().HasForeignKey(product => product.CategoryId).OnDelete(DeleteBehavior.Restrict);

        builder.OwnsMany(product => product.Translations, translation =>
        {
            translation.ToTable(AuditedTables.ProductTranslations);
            translation.WithOwner().HasForeignKey("ProductId");
            translation.Property(t => t.Locale)
                .HasConversion(TranslationMapping.LocaleConverter)
                .HasMaxLength(TranslationMapping.LocaleMaxLength);
            translation.HasKey("ProductId", nameof(ProductTranslation.Locale));
            translation.Property(t => t.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
            translation.Property(t => t.Description).HasMaxLength(Product.DescriptionMaxLength);

            // No two models share a name (decided 1405/09/01).
            translation.HasIndex(t => new { t.Locale, t.Name }).IsUnique();
        });

        builder.HasMany(product => product.Sizes).WithOne().HasForeignKey("ProductId").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(product => product.Variants).WithOne().HasForeignKey("ProductId").OnDelete(DeleteBehavior.Restrict);

        // The getters return sorted copies; EF reads and fills the lists behind them.
        builder.Navigation(product => product.Sizes).HasField("_sizes").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(product => product.Variants).HasField("_variants").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
