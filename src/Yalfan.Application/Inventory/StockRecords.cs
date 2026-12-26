using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory;

/// <summary>
/// Reads the materials' rows and saves a new one from a page that saw them all (task 6.2, ADR 0004). The stock itself
/// is worked out in one place, <see cref="MaterialStock"/>, from the rows as they are read, never again in SQL.
/// </summary>
internal static class StockRecords
{
    /// <summary>A material's stock; the unit is the material's now.</summary>
    public static async Task<MaterialStockDetails> StockAsync(
        IAppDbContext db, Guid materialId, Unit unit, CancellationToken cancellationToken)
    {
        return MaterialStockDetails.Of(materialId, unit.Code, await RowsAsync(db, materialId, cancellationToken));
    }

    /// <summary>What there is of a material, for a row about to be written.</summary>
    public static async Task<MaterialStock> ReckonAsync(IAppDbContext db, Guid materialId, CancellationToken cancellationToken) =>
        MaterialStock.Of(await RowsAsync(db, materialId, cancellationToken));

    /// <summary>
    /// The materials given, in their order, each with what there is of it. Every row of theirs is read: some dozens of
    /// materials with a few purchases a month are thousands of rows after years, one short query.
    /// </summary>
    public static async Task<IReadOnlyList<(Material Material, MaterialStock Stock)>> WithStockAsync(
        IAppDbContext db, IReadOnlyList<Material> materials, CancellationToken cancellationToken)
    {
        var ids = materials.Select(material => material.Id).ToList();
        var movements = await db.StockMovements.AsNoTracking()
            .Where(movement => ids.Contains(movement.MaterialId))
            .ToListAsync(cancellationToken);
        var byMaterial = movements.ToLookup(movement => movement.MaterialId);

        return materials.Select(material => (material, MaterialStock.Of(byMaterial[material.Id].ToList()))).ToList();
    }

    /// <summary>
    /// The material a row is written for, when the page that sends it is not stale: the unit it was typed in is still
    /// the material's, and no row was written since. The unit is asked too because changing it writes no row, and
    /// 50 metres would be saved as 50 rolls.
    /// </summary>
    public static async Task<Result<Unit>> CheckPageAsync(
        IAppDbContext db, Guid materialId, string? unit, int revision, CancellationToken cancellationToken)
    {
        if (await UnitAsync(db, materialId, cancellationToken) is not { } current)
        {
            return InventoryErrors.MaterialNotFound;
        }

        return current.Code == unit && await RevisionAsync(db, materialId, cancellationToken) == revision
            ? current
            : InventoryErrors.StockChanged;
    }

    /// <summary>
    /// Saves <paramref name="movement"/>, which took the number after the last one its page saw, and answers the stock.
    /// When another save took that number at the same moment the unique index refuses this one, and when the unit was
    /// changed at that moment the table's trigger does; either is answered as changed meanwhile, and any other failure
    /// is a bug and is thrown. Asking again keeps the database's error codes out of this layer (as ADR 0038 point 9).
    /// </summary>
    public static async Task<Result<MaterialStockDetails>> SaveAsync(
        IAppDbContext db, StockMovement movement, CancellationToken cancellationToken)
    {
        db.StockMovements.Add(movement);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The failed save was rolled back; the other one, which this save waited on, is committed.
            if (await RevisionAsync(db, movement.MaterialId, cancellationToken) != movement.Number - 1
                || await UnitAsync(db, movement.MaterialId, cancellationToken) != movement.Unit)
            {
                return InventoryErrors.StockChanged;
            }

            throw;
        }

        return await StockAsync(db, movement.MaterialId, movement.Unit, cancellationToken);
    }

    /// <summary>Whether a purchase or a count of the material stands, taken back by no other row.</summary>
    public static Task<bool> AnyStandingAsync(IAppDbContext db, Guid materialId, CancellationToken cancellationToken) =>
        db.StockMovements.AnyAsync(
            movement => movement.MaterialId == materialId
                && movement.ReversesId == null
                && !db.StockMovements.Any(other => other.ReversesId == movement.Id),
            cancellationToken);

    /// <summary>The number of the material's last row, 0 before the first.</summary>
    public static async Task<int> RevisionAsync(IAppDbContext db, Guid materialId, CancellationToken cancellationToken) =>
        await db.StockMovements
            .Where(movement => movement.MaterialId == materialId)
            .MaxAsync(movement => (int?)movement.Number, cancellationToken) ?? 0;

    /// <summary>The material's unit as the database holds it now, or null when there is no such material.</summary>
    public static Task<Unit?> UnitAsync(IAppDbContext db, Guid materialId, CancellationToken cancellationToken) =>
        db.Materials.AsNoTracking()
            .Where(material => material.Id == materialId)
            .Select(material => material.Unit)
            .SingleOrDefaultAsync(cancellationToken);

    private static Task<List<StockMovement>> RowsAsync(IAppDbContext db, Guid materialId, CancellationToken cancellationToken) =>
        db.StockMovements.AsNoTracking()
            .Where(movement => movement.MaterialId == materialId)
            .ToListAsync(cancellationToken);
}
