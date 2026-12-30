using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Sales;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// What the post costs a buyer of the store (task 12.2, ADR 0100): the one row the migration puts in, which the panel
/// changes. The table takes no second one.
/// </summary>
internal sealed class PostChargeConfiguration : IEntityTypeConfiguration<PostCharge>
{
    public void Configure(EntityTypeBuilder<PostCharge> builder)
    {
        builder.ToTable("post_charges", table =>
        {
            table.HasCheckConstraint("ck_post_charges_one", $"id = {PostCharge.OnlyId}");
            table.HasCheckConstraint("ck_post_charges_price", "price > 0 AND price_currency = 'IRR'");
            table.HasCheckConstraint(
                "ck_post_charges_free_from",
                "(free_from IS NULL) = (free_from_currency IS NULL) AND (free_from IS NULL OR (free_from > 0 AND free_from_currency = 'IRR'))");
        });
        builder.HasKey(charge => charge.Id);
        builder.Property(charge => charge.Id).ValueGeneratedNever();
        builder.ComplexProperty(charge => charge.Price, money => MoneyMapping.Map(money, "price", "price_currency"));
        builder.ComplexProperty(charge => charge.FreeFrom, money => MoneyMapping.Map(money!, "free_from", "free_from_currency"));

        // The UPDATE names the revision the row was read with, so of two saves in the same moment one is refused.
        builder.Property(charge => charge.Revision).IsConcurrencyToken();
    }
}
