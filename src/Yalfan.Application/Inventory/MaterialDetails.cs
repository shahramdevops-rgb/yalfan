using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory;

/// <summary>
/// A material as its own page shows it (task 6.1, ADR 0004); in a list it is <see cref="MaterialInStock"/>. <paramref name="Unit"/>
/// is one of the codes of <see cref="MaterialUnits.All"/>, whose word is the panel's; <paramref name="LowLevel"/>
/// is in it, or null when none is set.
/// </summary>
public sealed record MaterialDetails(Guid Id, string Name, string Unit, decimal? LowLevel, bool IsActive)
{
    internal static MaterialDetails Of(Material material) =>
        new(material.Id, material.Name, material.Unit.Code, material.LowLevel, material.IsActive);
}

internal static class MaterialNames
{
    /// <summary>
    /// Whether another material has the name, for a coded answer; the unique index stops one that slips past at the
    /// same moment.
    /// </summary>
    public static Task<bool> TakenAsync(IAppDbContext db, string name, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Materials.AnyAsync(material => material.Name == name && material.Id != exceptId, cancellationToken);
}
