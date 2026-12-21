using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.ReorderPhotos;

/// <summary>
/// The photos of one fabric and colour in their new order, as the operator left them after dragging
/// one: the whole list, as for the stages (ADR 0022). The first is the one on the bag's card.
/// </summary>
public sealed record ReorderPhotosCommand(Guid ProductId, Guid FabricId, Guid ColourId, IReadOnlyList<Guid>? PhotoIds);

public sealed class ReorderPhotosValidator : AbstractValidator<ReorderPhotosCommand>
{
    public ReorderPhotosValidator()
    {
        RuleFor(command => command.PhotoIds)
            .NotEmpty()
            .Must(ids => ids!.Distinct().Count() == ids!.Count)
            .WithErrorCode(CatalogErrors.PhotoOrderOutdated.Code);
    }
}

internal sealed class ReorderPhotosHandler(IAppDbContext db) : ICommandHandler<ReorderPhotosCommand, IReadOnlyList<PhotoDetails>>
{
    public async Task<Result<IReadOnlyList<PhotoDetails>>> Handle(ReorderPhotosCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Products.AnyAsync(product => product.Id == command.ProductId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var photos = await ModelPhotos.LoadPatternAsync(db, command.ProductId, command.FabricId, command.ColourId, cancellationToken);
        var reordered = ProductPhoto.Reorder(photos, command.PhotoIds!);
        if (reordered.IsFailure)
        {
            return reordered.Error;
        }

        // Only the photos whose place really changed are written, and each is audited.
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPhotos.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
