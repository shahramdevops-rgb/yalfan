using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetRateCard;

/// <summary>
/// The rates of one model in force on a day; <paramref name="On"/> empty means the workshop's
/// today (Tehran). This is the rate a work order issued that day copies (task 2.2).
/// </summary>
public sealed record GetRateCardQuery(Guid? ProductId, DateOnly? On);

/// <summary>
/// Every outside part of the model in the order of its page, each with the rate in force on
/// <paramref name="On"/>. A part with no rate yet is listed without one, so the screen shows what
/// is still missing. A switched-off part is listed with its flag: the model's page shows it greyed
/// in place, and a work order leaves it out (ADR 0022). An inside part takes no rate and is not
/// listed (ADR 0033).
/// </summary>
public sealed record RateCardDetails(
    Guid ProductId,
    int ProductNumber,
    string ProductName,
    DateOnly On,
    IReadOnlyList<PartRate> Parts);

/// <summary>The rate of one outside part: the pay for one piece in Rial and the day it started; both null when there is none.</summary>
public sealed record PartRate(PartSummary Part, long? Amount, DateOnly? StartsOn);

public sealed class GetRateCardValidator : AbstractValidator<GetRateCardQuery>
{
    public GetRateCardValidator()
    {
        RuleFor(query => query.ProductId).NotEmpty();
    }
}

internal sealed class GetRateCardHandler(IAppDbContext db, IClock clock)
    : IQueryHandler<GetRateCardQuery, RateCardDetails>
{
    public async Task<Result<RateCardDetails>> Handle(GetRateCardQuery query, CancellationToken cancellationToken)
    {
        var product = await PieceRateLookups.ProductAsync(db, query.ProductId!.Value, cancellationToken);
        if (product is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        var on = query.On ?? clock.Today;
        var parts = await PieceRateLookups.OutsidePartsAsync(db, product.Id, cancellationToken);
        var partIds = parts.Select(part => part.Id).ToList();

        // Every entry of the model's parts that has started by that day: a few per part, so the
        // rule of which one is in force runs in the Domain, not in SQL.
        var entries = await db.PieceRates.AsNoTracking()
            .Where(rate => partIds.Contains(rate.PartId) && rate.StartsOn <= on)
            .ToListAsync(cancellationToken);

        var rates = parts
            .Select(part =>
            {
                var inForce = RateCard.InForceOn(entries, part.Id, on);
                return new PartRate(part, inForce?.Amount.Amount, inForce?.StartsOn);
            })
            .ToList();

        return new RateCardDetails(product.Id, product.Number, product.PersianName, on, rates);
    }
}
