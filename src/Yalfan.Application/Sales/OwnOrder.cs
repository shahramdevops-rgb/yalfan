using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Catalog;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Sales;

namespace Yalfan.Application.Sales;

/// <summary>
/// A customer's own order as the store shows it to him (task 12.2, ADR 0100): what was bought at the prices of that day, the
/// post's cost (nothing when it was free, null when whoever takes the parcel pays for the sending), and where it goes, as he
/// typed it. Amounts in Rial.
/// </summary>
public sealed record OwnOrder(
    int Number,
    SalesOrderStatus Status,
    DateTimeOffset PlacedAt,
    IReadOnlyList<OwnOrderBag> Bags,
    long BagsTotal,
    long? PostCost,
    long Total,
    DeliveryMethod Method,
    string BuyerName,
    string? ReceiverName,
    string? ReceiverMobile,
    string City,
    string Address,
    string HouseNumber,
    string? Unit,
    string? PostalCode,
    bool IsGift,
    string? GiftMessage);

/// <summary>
/// One bag of it: its code (<paramref name="Number"/>, <paramref name="Key"/>), the names and the price copied onto the order, and
/// its main photo as it is now, or null once its photos are all taken off.
/// </summary>
public sealed record OwnOrderBag(int Number, int Key, string Name, string? SizeName, long UnitPrice, int Count, long Amount, StorePhoto? Photo);

internal static class OwnOrders
{
    /// <summary>The order as he is shown it, with each bag's photo of today.</summary>
    public static async Task<OwnOrder> DetailsAsync(IAppDbContext db, SalesOrder order, CancellationToken cancellationToken)
    {
        var patternIds = order.Lines.Select(line => line.PatternId).ToList();
        var photos = (await db.ProductPhotos.AsNoTracking()
                .Where(photo => patternIds.Contains(photo.PatternId) && photo.RemovedAt == null)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.PatternId);

        return new OwnOrder(
            order.Number,
            order.Status,
            order.PlacedAt,
            order.Lines
                .Select(line => new OwnOrderBag(
                    line.ModelNumber,
                    line.PatternNumber,
                    line.ModelName,
                    line.SizeName,
                    line.UnitPrice.Amount,
                    line.Count,
                    line.Amount.Amount,
                    ProductPhoto.InOrder(photos[line.PatternId]).FirstOrDefault() is { } photo ? StoreShelf.Photo(photo) : null))
                .ToList(),
            order.BagsTotal.Amount,
            order.PostCost?.Amount,
            order.Total.Amount,
            order.Method,
            order.BuyerName,
            order.ReceiverName,
            order.ReceiverMobile?.Value,
            order.City,
            order.Address,
            order.HouseNumber,
            order.Unit,
            order.PostalCode,
            order.IsGift,
            order.GiftMessage);
    }
}
