using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Production;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;
using static Yalfan.Application.History.AuditKeys;

namespace Yalfan.Application.History.GetModelHistory;

/// <summary>A model's change history, with its name, sizes, bags, parts (ADR 0033) and rates (ADR 0027).</summary>
public sealed record GetModelHistoryQuery(Guid ProductId, DateTimeOffset? Before);

internal sealed class GetModelHistoryHandler(IAppDbContext db) : IQueryHandler<GetModelHistoryQuery, HistoryPage>
{
    public async Task<Result<HistoryPage>> Handle(GetModelHistoryQuery query, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .Include(p => p.Sizes)
            .Include(p => p.Variants)
            .SingleOrDefaultAsync(p => p.Id == query.ProductId, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var parts = ProductPart.InOrder(
                await db.ProductParts.AsNoTracking().Where(part => part.ProductId == product.Id).ToListAsync(cancellationToken))
            .ToList();

        // A rate names only its part, and the part names the model (ADR 0033).
        var partIds = parts.Select(part => part.Id).ToList();
        var rates = await db.PieceRates.AsNoTracking()
            .Where(rate => partIds.Contains(rate.PartId))
            .Select(rate => new { rate.Id, rate.PartId })
            .ToListAsync(cancellationToken);

        var patterns = await db.ProductPatterns.AsNoTracking().Where(pattern => pattern.ProductId == product.Id).ToListAsync(cancellationToken);
        var photos = await db.ProductPhotos.AsNoTracking().Where(photo => photo.ProductId == product.Id).ToListAsync(cancellationToken);

        // Sizes, bags, the store's bags, photos, parts and rates are never deleted (a photo taken off keeps its row), so today's rows are every row the model
        // ever had. Only the Persian translation is read: the panel is Persian, and the store's other
        // languages join the history when they get a screen (Phase 11).
        var sizeKeys = product.Sizes.Select(size => Key(size.Id)).ToList();
        var page = await AuditTrail.ReadAsync(
            db,
            [
                new AuditedRows(AuditedTables.Products, [Key(product.Id)]),
                new AuditedRows(AuditedTables.ProductTranslations, [Persian(product.Id)]),
                new AuditedRows(AuditedTables.ProductSizes, sizeKeys),
                new AuditedRows(AuditedTables.ProductSizeTranslations, product.Sizes.Select(size => Persian(size.Id)).ToList()),
                new AuditedRows(AuditedTables.ProductVariants, product.Variants.Select(variant => Key(variant.Id)).ToList()),
                new AuditedRows(AuditedTables.ProductPatterns, patterns.Select(pattern => Key(pattern.Id)).ToList()),
                new AuditedRows(AuditedTables.ProductPhotos, photos.Select(photo => Key(photo.Id)).ToList()),
                new AuditedRows(AuditedTables.ProductParts, parts.Select(part => Key(part.Id)).ToList()),
                new AuditedRows(AuditedTables.PieceRates, rates.Select(rate => Key(rate.Id)).ToList()),
            ],
            query.Before,
            cancellationToken);

        var names = new HistoryNames();

        foreach (var size in product.Sizes)
        {
            names.Parts[Key(size.Id)] = new PartName(size.PersianName, size.Position);
            names.Ids[Key(size.Id)] = size.PersianName;
        }

        foreach (var variant in product.Variants)
        {
            names.Parts[Key(variant.Id)] = new PartName(variant.Sku, variant.Number);
        }

        // A part reads in the order the model's page lists it: outside first, then inside.
        for (var index = 0; index < parts.Count; index++)
        {
            names.Parts[Key(parts[index].Id)] = new PartName(parts[index].Name, index);
        }

        // A rate reads under its part's name, in the order of the parts. Parts are never deleted,
        // so the part of a rate is always found.
        foreach (var rate in rates)
        {
            var part = parts.FindIndex(p => p.Id == rate.PartId);
            names.Parts[Key(rate.Id)] = new PartName(parts[part].Name, part);
        }

        var stages = await StageLists.InOrderAsync(db, cancellationToken);

        // The kind of work of an outside part, by the stage's name; stages are never deleted.
        foreach (var stage in stages)
        {
            names.Ids[Key(stage.Id)] = stage.Name;
        }

        var categoryIds = page.IdsIn(AuditedTables.Products, "categoryId");
        foreach (var category in await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToListAsync(cancellationToken))
        {
            names.Ids[Key(category.Id)] = category.PersianName;
        }

        // The fabrics and colours named on this page of the history.
        var fabricIds = page.IdsIn(AuditedTables.ProductVariants, "fabricId").Concat(page.IdsIn(AuditedTables.ProductPatterns, "fabricId")).Distinct().ToList();
        foreach (var fabric in await db.Fabrics.AsNoTracking().Where(f => fabricIds.Contains(f.Id)).ToListAsync(cancellationToken))
        {
            names.Ids[Key(fabric.Id)] = fabric.PersianName;
        }

        var colourIds = page.IdsIn(AuditedTables.ProductVariants, "colourId").ToList();
        foreach (var colour in await db.Colours.AsNoTracking().Where(c => colourIds.Contains(c.Id)).ToListAsync(cancellationToken))
        {
            names.Ids[Key(colour.Id)] = colour.PersianName;
        }

        // A bag of the store is named by its number in the model, as the panel heads it, and a photo by its bag's.
        var numbers = patterns.ToDictionary(pattern => pattern.Id, pattern => pattern.Number);
        foreach (var pattern in patterns)
        {
            names.Parts[Key(pattern.Id)] = new PartName(pattern.Number.ToString(CultureInfo.InvariantCulture), pattern.Number);
        }

        foreach (var photo in photos)
        {
            names.Parts[Key(photo.Id)] = new PartName(numbers[photo.PatternId].ToString(CultureInfo.InvariantCulture), photo.Position);
        }

        return await HistoryAssembler.AssembleAsync(db, page, names, cancellationToken);
    }
}
