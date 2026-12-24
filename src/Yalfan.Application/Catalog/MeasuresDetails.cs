using Yalfan.Domain.Catalog;

namespace Yalfan.Application.Catalog;

/// <summary>How large a bag is, in whole centimetres, each null when it was not typed (ADR 0081); the same in the panel and the store.</summary>
public sealed record MeasuresDetails(int? Width, int? Height, int? Depth, int? Strap)
{
    internal static MeasuresDetails Of(BagMeasures measures) => new(measures.Width, measures.Height, measures.Depth, measures.Strap);
}
