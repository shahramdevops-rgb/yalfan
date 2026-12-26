using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// What was bought and counted of each material (task 6.2, ADR 0004). The table's trigger refuses an UPDATE, a DELETE
/// and a TRUNCATE, a row out of turn or in another unit than its material's, and one that takes back a row it does not
/// repeat; a trigger on the materials refuses another unit while a row stands in the old one.
/// </summary>
internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        // The Domain's rules on one row, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable("stock_movements", table =>
        {
            table.HasCheckConstraint("ck_stock_movements_kind", "kind IN ('Purchase', 'Count')");

            // So the stock is never below zero: a count is zero or more, and all else adds to it.
            table.HasCheckConstraint("ck_stock_movements_amount", "amount >= 0 AND amount <= 1000000 AND (amount > 0 OR kind = 'Count')");
            table.HasCheckConstraint("ck_stock_movements_number", "number > 0");

            // Only a purchase is asked whether it was on the shelf when the count was made.
            table.HasCheckConstraint("ck_stock_movements_on_shelf", "on_shelf_at_count IS NULL OR kind = 'Purchase'");

            // Why, exactly on a row that takes another back, and never blank.
            table.HasCheckConstraint("ck_stock_movements_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL)");
            table.HasCheckConstraint("ck_stock_movements_reason_not_blank", "reason ~ '[^[:space:]]'");
            table.HasCheckConstraint("ck_stock_movements_not_self", "reverses_id IS NULL OR reverses_id <> id");
        });
        builder.HasKey(movement => movement.Id);
        builder.Property(movement => movement.Id).ValueGeneratedNever();

        // Restrict: a material is only switched off (ADR 0022), never deleted from under its rows.
        builder.HasOne<Material>().WithMany().HasForeignKey(movement => movement.MaterialId).OnDelete(DeleteBehavior.Restrict);

        // Unique per material: of two saves from pages that saw the same revision, one takes the number and the other is
        // refused, even at the same moment (as ADR 0039). A stock is read by it too.
        builder.HasIndex(movement => new { movement.MaterialId, movement.Number }).IsUnique();

        builder.Property(movement => movement.Kind).HasConversion<string>().HasMaxLength(10);

        // Three decimal places, the finest unit's, as the low level.
        builder.Property(movement => movement.Amount).HasPrecision(12, 3);
        builder.Property(movement => movement.Unit)
            .HasConversion(unit => unit.Code, code => MaterialUnits.Find(code)!)
            .HasMaxLength(Unit.MaxCodeLength)
            .IsRequired();

        // Restrict, and unique: a row is taken back once, even by two saves at the same moment.
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(movement => movement.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(movement => movement.ReversesId).IsUnique().HasFilter("reverses_id IS NOT NULL");

        builder.Property(movement => movement.Reason).HasMaxLength(StockMovement.ReasonMaxLength);

        builder.Ignore(movement => movement.IsReversal);
    }
}
