using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Application.History;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// Each model's own parts (ADR 0033). The three inside parts the models already entered start
/// with are inserted by the migration that creates the table; a new model gets them from its
/// use case, so they are audited.
/// </summary>
internal sealed class ProductPartConfiguration : IEntityTypeConfiguration<ProductPart>
{
    public void Configure(EntityTypeBuilder<ProductPart> builder)
    {
        // The Domain's rule, repeated where a bug or a hand-written query cannot pass it: an
        // outside part names its kind of work, an inside one never does.
        builder.ToTable(AuditedTables.ProductParts, table =>
            table.HasCheckConstraint(
                "ck_product_parts_stage_on_outside_only",
                "(place = 'Outside') = (stage_id IS NOT NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(ProductPart.NameMaxLength).IsRequired();

        // Stored by name ("Outside"), as the users' roles are, so a query and the audit read it.
        builder.Property(x => x.Place).HasConversion<string>().HasMaxLength(10);

        // Restrict: a model or a stage with parts must never disappear under them.
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Stage>().WithMany().HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Restrict);

        // A name once among the model's active parts, also in the database: the handler's check
        // cannot see a duplicate saved at the same moment. Only the active ones, because a part
        // added on the wrong side is switched off and added again under the same name.
        builder.HasIndex(x => new { x.ProductId, x.Name }).IsUnique().HasFilter("is_active");

        // Not unique, for the stages' reason (ADR 0022): dragging rewrites the positions in one
        // save, and a unique index checked row by row would fail a swap half way.
        builder.Property(x => x.Position);
    }
}
