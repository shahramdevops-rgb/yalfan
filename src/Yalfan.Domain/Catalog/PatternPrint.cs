namespace Yalfan.Domain.Catalog;

/// <summary>
/// A print on one of a model's bags in the store (task 11.5d, ADR 0085). Part of <see cref="ProductPattern"/>; the
/// print itself is a row of the shared list, pointed at by its id.
/// </summary>
public sealed class PatternPrint
{
    internal PatternPrint(Guid printId)
    {
        PrintId = printId;
    }

    public Guid PrintId { get; private set; }
}
