using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// A bag's measures as four columns of its row, each empty until it is typed (ADR 0081): of the model's,
/// or of the size's when the model has sizes. The unit is in the columns' names, since a bare number in a
/// hand-written query could be read as anything.
/// </summary>
internal static class BagMeasuresMapping
{
    private static readonly string[] Columns = ["width_cm", "height_cm", "depth_cm", "strap_cm"];

    public static void Map(ComplexPropertyBuilder<BagMeasures> measures)
    {
        measures.IsRequired();
        measures.Property(m => m.Width).HasColumnName(Columns[0]);
        measures.Property(m => m.Height).HasColumnName(Columns[1]);
        measures.Property(m => m.Depth).HasColumnName(Columns[2]);
        measures.Property(m => m.Strap).HasColumnName(Columns[3]);
    }

    /// <summary>Holds each in the Domain's range, also against a hand-written query; an empty one passes.</summary>
    public static void Check<T>(TableBuilder<T> table, string name)
        where T : class =>
        table.HasCheckConstraint(
            name, string.Join(" AND ", Columns.Select(column => $"{column} BETWEEN 1 AND {BagMeasures.MaxCentimetres}")));
}
