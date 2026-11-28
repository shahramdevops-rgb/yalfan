namespace Yalfan.Domain.Production;

/// <summary>
/// Where a part of a model is done (ADR 0033). It is chosen when the part is added and never
/// changes: anyone in the workshop may do inside work, so it is never moved to a contractor or
/// back (decided 1405/09/08).
/// </summary>
public enum PartPlace
{
    /// <summary>Given to an outside contractor, paid by the piece, on a work order (Phase 2).</summary>
    Outside,

    /// <summary>Done in the workshop by whoever is free: no contractor, no rate, no work order.</summary>
    Inside,
}
