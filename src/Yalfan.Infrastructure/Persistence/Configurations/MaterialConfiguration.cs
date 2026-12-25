using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>What the workshop buys and uses up (task 6.1, ADR 0004).</summary>
internal sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.ToTable("materials", table =>
            table.HasCheckConstraint("ck_materials_low_level_positive", "low_level > 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // Persian alphabetical order, as for the people (ADR 0019).
        builder.Property(x => x.Name)
            .HasMaxLength(Material.NameMaxLength)
            .UseCollation(PersianCollation.Name)
            .IsRequired();

        // Unique names, also in the database: the handler's check cannot see a duplicate saved at the same moment.
        builder.HasIndex(x => x.Name).IsUnique();

        // The unit's code alone; how finely it is divided is the code's, so the two cannot disagree.
        builder.Property(x => x.Unit)
            .HasConversion(unit => unit.Code, code => MaterialUnits.Find(code)!)
            .HasMaxLength(Unit.MaxCodeLength)
            .IsRequired();

        // Three decimal places, the finest unit's (a gram of a kilogram).
        builder.Property(x => x.LowLevel).HasPrecision(12, 3);
    }
}
