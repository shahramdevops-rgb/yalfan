using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Catalog;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Application.Common.Validation;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Sales;

namespace Yalfan.Application.Sales.PlaceOrder;

/// <summary>
/// The logged-in customer leaves an order at the store (task 12.2, ADR 0100). <paramref name="FormKey"/> is the form's own, so the
/// same one sent twice is one order. <paramref name="ShownBags"/> and <paramref name="ShownPost"/> are what the page said the bags
/// and the post cost, in Rial: with another figure today nothing is saved, since nobody buys at a price he has not seen.
/// The receiver's name and mobile are read only when it is <paramref name="ForSomeoneElse"/>, and the card's words only for a gift.
/// </summary>
public sealed record PlaceOrderCommand(
    Guid? FormKey,
    IReadOnlyList<OrderedBag>? Bags,
    long? ShownBags,
    long? ShownPost,
    string? BuyerName,
    bool ForSomeoneElse,
    string? ReceiverName,
    string? ReceiverMobile,
    string? City,
    string? Address,
    string? HouseNumber,
    string? Unit,
    string? PostalCode,
    DeliveryMethod? Method,
    bool IsGift,
    string? GiftMessage);

/// <summary>
/// The order the form made. <paramref name="SentOtherwise"/> when it was made by the same form sent before with something else in it, an
/// address put right after the first answer was lost: it is not in the order, and the page has to say so.
/// </summary>
public sealed record PlacedOrder(OwnOrder Order, bool SentOtherwise);

/// <summary>A bag as the cart names it (ADR 0098): the model's number, the bag's in it, the size by its id, and how many.</summary>
public sealed record OrderedBag(int Number, int Key, Guid? SizeId, int Count);

public sealed class PlaceOrderValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderValidator()
    {
        RuleFor(command => command.FormKey).NotEmpty();
        RuleFor(command => command.ShownBags).NotNull();
        RuleFor(command => command.ShownPost).NotNull();
        RuleFor(command => command.Bags).Cascade(CascadeMode.Stop).NotEmpty()
            .Must(bags => bags!.Count <= SalesOrder.MaxLines)
            .Must(bags => bags!.All(bag => bag is { Count: >= 1 and <= SalesOrder.MaxOfOne }))
            .Must(bags => bags!.DistinctBy(bag => (bag.Number, bag.Key, bag.SizeId)).Count() == bags!.Count);

        // Each on its own field, all of them at once, so the page points at every one that is wrong.
        RuleFor(command => command.BuyerName).NotEmpty().MaximumLength(OrderDelivery.NameMaxLength);
        RuleFor(command => command.City).NotEmpty().MaximumLength(OrderDelivery.CityMaxLength);
        RuleFor(command => command.Address).NotEmpty().MaximumLength(OrderDelivery.AddressMaxLength);
        RuleFor(command => command.HouseNumber).NotEmpty().MaximumLength(OrderDelivery.HouseNumberMaxLength);
        RuleFor(command => command.Unit).MaximumLength(OrderDelivery.UnitMaxLength);
        RuleFor(command => command.PostalCode)
            .Must(code => OrderDelivery.PostalCodeIn(code).IsSuccess).WithErrorCode(SalesErrors.PostalCodeInvalid.Code);
        RuleFor(command => command.Method).NotNull().IsInEnum();

        When(command => command.ForSomeoneElse, () =>
        {
            RuleFor(command => command.ReceiverName).NotEmpty().MaximumLength(OrderDelivery.NameMaxLength);
            RuleFor(command => command.ReceiverMobile).MustBeMobileNumber();
        });
        When(command => command.IsGift, () =>
        {
            RuleFor(command => command.GiftMessage).MaximumLength(OrderDelivery.GiftMessageMaxLength);
            RuleFor(command => command.Method)
                .Must(method => method is DeliveryMethod.Post or null).WithErrorCode(SalesErrors.GiftByPostOnly.Code);
        });
    }
}

internal sealed class PlaceOrderHandler(IAppDbContext db, ICurrentCustomer current, ISalesOrderNumbers numbers, IClock clock)
    : ICommandHandler<PlaceOrderCommand, PlacedOrder>
{
    public async Task<Result<PlacedOrder>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        if (current.CustomerId is not { } customerId)
        {
            return IdentityErrors.CustomerSessionOver;
        }

        var delivery = OrderDelivery.Create(
            command.BuyerName,
            command.ForSomeoneElse ? (command.ReceiverName, command.ReceiverMobile) : null,
            command.City,
            command.Address,
            command.HouseNumber,
            command.Unit,
            command.PostalCode,
            command.Method!.Value,
            (command.IsGift, command.GiftMessage));
        if (delivery.IsFailure)
        {
            return delivery.Error;
        }

        var formKey = command.FormKey!.Value;
        if (await SentBeforeAsync(customerId, formKey, cancellationToken) is { } sent)
        {
            return await AnswerAsync(sent);
        }

        // Two at the same moment may both pass the last place: one more order to read, and nothing else.
        var now = clock.UtcNow;
        var dayAgo = now - TimeSpan.FromDays(1);
        if (await db.SalesOrders.CountAsync(order => order.CustomerId == customerId && order.PlacedAt > dayAgo, cancellationToken)
            >= SalesOrder.MaxPerDay)
        {
            return SalesErrors.TooManyOrders;
        }

        // By the shelf itself, so what is sold is exactly what the store shows (ADR 0060), at its price of this moment.
        var shelf = await StoreShelf.LoadAsync(db, number: null, cancellationToken);
        var bags = new List<SoldBag>();
        foreach (var asked in command.Bags!)
        {
            if (Sold(shelf, asked) is not { } bag)
            {
                return SalesErrors.BagNotSold;
            }

            bags.Add(bag);
        }

        var post = await db.PostCharges.AsNoTracking().SingleAsync(cancellationToken);
        var total = bags.Aggregate(Money.Zero(Currency.Irr), (sum, bag) => sum + (bag.UnitPrice * bag.Count));
        if (total.Amount != command.ShownBags
            || (delivery.Value.Method == DeliveryMethod.Post && post.For(total).Amount != command.ShownPost))
        {
            return SalesErrors.PricesChanged;
        }

        var order = SalesOrder.Place(
            await numbers.NextAsync(cancellationToken), customerId, formKey, bags, delivery.Value, post, now);
        db.SalesOrders.Add(order);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same form sent twice at the same moment: the database took one, and both are answered it. Anything else
            // is a bug and is thrown.
            if (await SentBeforeAsync(customerId, formKey, cancellationToken) is { } other)
            {
                return await AnswerAsync(other);
            }

            throw;
        }

        return await AnswerAsync(order);

        async Task<PlacedOrder> AnswerAsync(SalesOrder left)
        {
            var asked = command.Bags!.Select(bag => (bag.Number, bag.Key, bag.SizeId, bag.Count)).ToHashSet();
            var same = left.WasLeftFor(delivery.Value)
                && asked.SetEquals(left.Lines.Select(line => (line.ModelNumber, line.PatternNumber, line.SizeId, line.Count)));
            return new PlacedOrder(await OwnOrders.DetailsAsync(db, left, cancellationToken), SentOtherwise: !same);
        }
    }

    private Task<SalesOrder?> SentBeforeAsync(Guid customerId, Guid formKey, CancellationToken cancellationToken) =>
        db.SalesOrders.AsNoTracking()
            .Include(order => order.Lines)
            .SingleOrDefaultAsync(order => order.CustomerId == customerId && order.FormKey == formKey, cancellationToken);

    /// <summary>The bag as the store sells it now, by its Persian names, or nothing when it does not.</summary>
    private static SoldBag? Sold(Shelf shelf, OrderedBag asked)
    {
        var model = shelf.Models.SingleOrDefault(each => each.Model.Number == asked.Number);
        var pattern = model?.Patterns.SingleOrDefault(each => each.Key == asked.Key);
        if (model is null || pattern is not { IsSoldOut: false } || model.Model.Price is not { } price)
        {
            return null;
        }

        // A model with sizes is bought in one of them, and one without in none.
        var size = model.Sizes.SingleOrDefault(each => each.Id == asked.SizeId);
        if ((size is null) != (asked.SizeId is null && model.Sizes.Count == 0))
        {
            return null;
        }

        return new SoldBag(
            pattern.Id, size?.Id, asked.Number, asked.Key, model.Model.PersianName, size?.PersianName, price, asked.Count);
    }
}
