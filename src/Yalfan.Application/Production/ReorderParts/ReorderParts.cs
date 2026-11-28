using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.ReorderParts;

/// <summary>
/// A model's parts in their new order, as the operator left them after dragging one: the whole
/// list, as for the stages (ADR 0022), so one made from an old copy is refused, not half applied.
/// Each part keeps its side; the order is for reading only (ADR 0033).
/// </summary>
public sealed record ReorderPartsCommand(Guid ProductId, IReadOnlyList<Guid>? PartIds);

public sealed class ReorderPartsValidator : AbstractValidator<ReorderPartsCommand>
{
    public ReorderPartsValidator()
    {
        RuleFor(command => command.PartIds)
            .NotEmpty()
            .Must(ids => ids!.Count <= ProductPart.MaxPerProduct)
            .Must(ids => ids!.Distinct().Count() == ids!.Count)
            .WithErrorCode(ProductionErrors.PartOrderOutdated.Code);
    }
}

internal sealed class ReorderPartsHandler(IAppDbContext db) : ICommandHandler<ReorderPartsCommand, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(ReorderPartsCommand command, CancellationToken cancellationToken)
    {
        if (await ModelParts.ProductIsActiveAsync(db, command.ProductId, cancellationToken) is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        var parts = await ModelParts.LoadAsync(db, command.ProductId, cancellationToken);
        var reordered = ProductPart.Reorder(parts, command.PartIds!);
        if (reordered.IsFailure)
        {
            return reordered.Error;
        }

        // Only the parts whose place really changed are written, and each is audited.
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelParts.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
