using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// One entry of the rate card as the panel shows it. <paramref name="PartId"/> is the model's
/// outside part; the panel has its name from the part list. <paramref name="Amount"/> is the pay
/// for one piece in Rial (ADR 0002). <paramref name="IsReplaced"/> is true when a later entry
/// with the same start date corrected it (ADR 0021).
/// </summary>
public sealed record PieceRateEntry(
    Guid Id,
    Guid PartId,
    long Amount,
    DateOnly StartsOn,
    DateTimeOffset EnteredAt,
    bool IsReplaced)
{
    internal static PieceRateEntry Of(PieceRate rate, bool isReplaced) =>
        new(rate.Id, rate.PartId, rate.Amount.Amount, rate.StartsOn, rate.EnteredAt, isReplaced);
}

internal static class PieceRateLookups
{
    /// <summary>The model a rate card is read for, with its translations for the Persian name; null when it does not exist.</summary>
    public static Task<Product?> ProductAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);

    /// <summary>
    /// The model's outside parts, switched-off ones included, in the order of its page
    /// (ProductPart.InOrder): only an outside part takes a rate (ADR 0033).
    /// </summary>
    public static async Task<List<PartSummary>> OutsidePartsAsync(
        IAppDbContext db,
        Guid productId,
        CancellationToken cancellationToken) =>
        (await ModelParts.InOrderAsync(db, productId, cancellationToken))
            .Where(part => part.Place == PartPlace.Outside)
            .ToList();
}
