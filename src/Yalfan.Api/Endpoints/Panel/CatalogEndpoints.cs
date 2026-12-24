using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Catalog;
using Yalfan.Application.Catalog.AddPhoto;
using Yalfan.Application.Catalog.AddSize;
using Yalfan.Application.Catalog.AddVariants;
using Yalfan.Application.Catalog.CreateCategory;
using Yalfan.Application.Catalog.CreateColour;
using Yalfan.Application.Catalog.CreateFabric;
using Yalfan.Application.Catalog.CreateProduct;
using Yalfan.Application.Catalog.GetProduct;
using Yalfan.Application.Catalog.ListCategories;
using Yalfan.Application.Catalog.ListColours;
using Yalfan.Application.Catalog.ListFabrics;
using Yalfan.Application.Catalog.ListPatterns;
using Yalfan.Application.Catalog.RemovePhoto;
using Yalfan.Application.Catalog.RenameCategory;
using Yalfan.Application.Catalog.RenameColour;
using Yalfan.Application.Catalog.RenameFabric;
using Yalfan.Application.Catalog.RenameSize;
using Yalfan.Application.Catalog.ReorderPhotos;
using Yalfan.Application.Catalog.SetPatternColours;
using Yalfan.Application.Catalog.SetPatternFabric;
using Yalfan.Application.Catalog.ReorderSizes;
using Yalfan.Application.Catalog.SearchProducts;
using Yalfan.Application.Catalog.SetCategoryActive;
using Yalfan.Application.Catalog.SetColourActive;
using Yalfan.Application.Catalog.SetFabricActive;
using Yalfan.Application.Catalog.SetMeasures;
using Yalfan.Application.Catalog.SetProductActive;
using Yalfan.Application.Catalog.SetProductInStore;
using Yalfan.Application.Catalog.SetProductPrice;
using Yalfan.Application.Catalog.SetVariantActive;
using Yalfan.Application.Catalog.UpdateProduct;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Models, their variants, and the lists they are built from. Every staff role may use them,
/// because the operator enters the models (roadmap 1.6).
/// </summary>
public sealed class CatalogEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var catalog = endpoints.MapGroup("/panel/catalog").WithTags("Catalog").RequireAuthorization(Policies.Staff);

        MapCategories(catalog.MapGroup("/categories"));
        MapFabrics(catalog.MapGroup("/fabrics"));
        MapColours(catalog.MapGroup("/colours"));
        MapProducts(catalog.MapGroup("/products"));
    }

    private static void MapCategories(RouteGroupBuilder categories)
    {
        categories.MapGet("/", async Task<Results<Ok<IReadOnlyList<CatalogListItem>>, ProblemHttpResult>> (
                IQueryHandler<ListCategoriesQuery, IReadOnlyList<CatalogListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListCategoriesQuery(), cancellationToken)).ToOk());

        categories.MapPost("/", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                CreateCategoryCommand command,
                ICommandHandler<CreateCategoryCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        categories.MapPut("/{id:guid}", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<RenameCategoryCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameCategoryCommand(id, request.Name), cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the pickers for new work (ADR 0022).
        categories.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetCategoryActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetCategoryActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        categories.MapPost("/{id:guid}/activate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetCategoryActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetCategoryActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapFabrics(RouteGroupBuilder fabrics)
    {
        fabrics.MapGet("/", async Task<Results<Ok<IReadOnlyList<CatalogListItem>>, ProblemHttpResult>> (
                IQueryHandler<ListFabricsQuery, IReadOnlyList<CatalogListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListFabricsQuery(), cancellationToken)).ToOk());

        fabrics.MapPost("/", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                CreateFabricCommand command,
                ICommandHandler<CreateFabricCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        fabrics.MapPut("/{id:guid}", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<RenameFabricCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameFabricCommand(id, request.Name), cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the pickers for new work (ADR 0022).
        fabrics.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetFabricActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetFabricActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        fabrics.MapPost("/{id:guid}/activate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetFabricActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetFabricActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapColours(RouteGroupBuilder colours)
    {
        colours.MapGet("/", async Task<Results<Ok<IReadOnlyList<CatalogListItem>>, ProblemHttpResult>> (
                IQueryHandler<ListColoursQuery, IReadOnlyList<CatalogListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListColoursQuery(), cancellationToken)).ToOk());

        colours.MapPost("/", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                CreateColourCommand command,
                ICommandHandler<CreateColourCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        colours.MapPut("/{id:guid}", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<RenameColourCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameColourCommand(id, request.Name), cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the pickers for new work (ADR 0022).
        colours.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetColourActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetColourActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        colours.MapPost("/{id:guid}/activate", async Task<Results<Ok<CatalogListItem>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetColourActiveCommand, CatalogListItem> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetColourActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapProducts(RouteGroupBuilder products)
    {
        products.MapGet("/", async Task<Results<Ok<PagedList<ProductListItem>>, ProblemHttpResult>> (
                string? search,
                int? page,
                int? pageSize,
                bool? isActive,
                IQueryHandler<SearchProductsQuery, PagedList<ProductListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SearchProductsQuery(search, page, pageSize, isActive), cancellationToken)).ToOk());

        products.MapPost("/", async Task<Results<Ok<CreateProductResponse>, ProblemHttpResult>> (
                CreateProductCommand command,
                ICommandHandler<CreateProductCommand, CreateProductResponse> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        products.MapGet("/{id:guid}", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetProductQuery, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetProductQuery(id), cancellationToken)).ToOk());

        products.MapPut("/{id:guid}", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                UpdateProductRequest request,
                ICommandHandler<UpdateProductCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new UpdateProductCommand(id, request.Name, request.Description, request.CategoryId),
                    cancellationToken)).ToOk());

        products.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetProductActiveCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        products.MapPost("/{id:guid}/activate", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetProductActiveCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductActiveCommand(id, IsActive: true), cancellationToken)).ToOk());

        // The store's switch (task 11.1, ADR 0060), on the model's page with its photos.
        products.MapPost("/{id:guid}/show-in-store", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetProductInStoreCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductInStoreCommand(id, IsInStore: true), cancellationToken)).ToOk());

        products.MapPost("/{id:guid}/hide-from-store", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetProductInStoreCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductInStoreCommand(id, IsInStore: false), cancellationToken)).ToOk());

        // What the store sells it for (task 11.5, ADR 0079), beside the switch.
        products.MapPut("/{id:guid}/price", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                SetProductPriceRequest request,
                ICommandHandler<SetProductPriceCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductPriceCommand(id, request.Amount, request.Shown), cancellationToken)).ToOk());

        // How large a bag of a model with no sizes is (task 11.5b, ADR 0081); of one with sizes, on each size.
        products.MapPut("/{id:guid}/measures", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                SetMeasuresRequest request,
                ICommandHandler<SetMeasuresCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(request.For(id, sizeId: null), cancellationToken)).ToOk());

        MapVariants(products.MapGroup("/{id:guid}/variants"));
        MapSizes(products.MapGroup("/{id:guid}/sizes"));
        MapPatterns(products.MapGroup("/{id:guid}/patterns"));
        MapPhotos(products.MapGroup("/{id:guid}/photos"));
    }

    /// <summary>
    /// The model's bags in the store, each made by its photos (task 11.4i, ADR 0067); the files themselves are
    /// PhotoEndpoints'. Every change answers all the bags, so the page shows exactly what was saved.
    /// </summary>
    private static void MapPatterns(RouteGroupBuilder patterns)
    {
        patterns.MapGet("/", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<ListPatternsQuery, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListPatternsQuery(id), cancellationToken)).ToOk());

        // A new bag, made by its first photo, so none exists with no photo. The file itself is the body,
        // not a form: one file and the ids in the path need none. What it is, is read from its bytes, so
        // its declared type is always the same.
        patterns.MapPost("/", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                HttpRequest request,
                ICommandHandler<AddPhotoCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                await AddPhotoAsync(request, handler, id, patternId: null, cancellationToken))
            .Accepts<Stream>("application/octet-stream");

        patterns.MapPost("/{patternId:guid}/photos", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                Guid patternId,
                HttpRequest request,
                ICommandHandler<AddPhotoCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                await AddPhotoAsync(request, handler, id, patternId, cancellationToken))
            .Accepts<Stream>("application/octet-stream");

        patterns.MapPut("/{patternId:guid}/photos/order", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                Guid patternId,
                ReorderPhotosRequest request,
                ICommandHandler<ReorderPhotosCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ReorderPhotosCommand(id, patternId, request.PhotoIds), cancellationToken)).ToOk());

        patterns.MapPut("/{patternId:guid}/fabric", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                Guid patternId,
                SetPatternFabricRequest request,
                ICommandHandler<SetPatternFabricCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetPatternFabricCommand(id, patternId, request.FabricId), cancellationToken)).ToOk());

        // Its colours where the guess was wrong (task 11.4j, ADR 0071): the whole list, as the operator left it.
        patterns.MapPut("/{patternId:guid}/colours", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                Guid patternId,
                SetPatternColoursRequest request,
                ICommandHandler<SetPatternColoursCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetPatternColoursCommand(id, patternId, request.Colours), cancellationToken)).ToOk());
    }

    /// <summary>A photo is taken off by its own id, whichever bag it is of; the last takes its bag with it.</summary>
    private static void MapPhotos(RouteGroupBuilder photos) =>
        photos.MapDelete("/{photoId:guid}", async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> (
                Guid id,
                Guid photoId,
                ICommandHandler<RemovePhotoCommand, IReadOnlyList<PatternDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RemovePhotoCommand(id, photoId), cancellationToken)).ToOk());

    private static async Task<Results<Ok<IReadOnlyList<PatternDetails>>, ProblemHttpResult>> AddPhotoAsync(
        HttpRequest request,
        ICommandHandler<AddPhotoCommand, IReadOnlyList<PatternDetails>> handler,
        Guid productId,
        Guid? patternId,
        CancellationToken cancellationToken)
    {
        var picture = await ReadPhotoAsync(request, cancellationToken);
        return picture.IsFailure
            ? Result.Failure<IReadOnlyList<PatternDetails>>(picture.Error).ToOk()
            : (await handler.Handle(new AddPhotoCommand(productId, patternId, picture.Value), cancellationToken)).ToOk();
    }

    /// <summary>
    /// The heaviest photo taken, 25 MB: a phone's largest JPEG is about 15. Under the server's own
    /// limit of 30 MB, so what is a little too heavy is refused with a code the panel has words for.
    /// </summary>
    private const int MaxPhotoBytes = 25 * 1024 * 1024;

    /// <summary>The whole file in memory, never more than the limit whatever its length was said to be.</summary>
    private static async Task<Result<ReadOnlyMemory<byte>>> ReadPhotoAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxPhotoBytes)
        {
            return CatalogErrors.PhotoTooLarge;
        }

        using var picture = new MemoryStream((int)(request.ContentLength ?? 0));
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (picture.Length + read > MaxPhotoBytes)
            {
                return CatalogErrors.PhotoTooLarge;
            }

            picture.Write(buffer, 0, read);
        }

        // The stream's own memory, not a copy of it: two photos' worth would be held for one.
        return new ReadOnlyMemory<byte>(picture.GetBuffer(), 0, (int)picture.Length);
    }

    private static void MapVariants(RouteGroupBuilder variants)
    {
        variants.MapPost("/", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                AddVariantsRequest request,
                ICommandHandler<AddVariantsCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new AddVariantsCommand(id, request.Variants), cancellationToken)).ToOk());

        variants.MapPost("/{variantId:guid}/deactivate", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                Guid variantId,
                ICommandHandler<SetVariantActiveCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetVariantActiveCommand(id, variantId, IsActive: false), cancellationToken)).ToOk());

        variants.MapPost("/{variantId:guid}/activate", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                Guid variantId,
                ICommandHandler<SetVariantActiveCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetVariantActiveCommand(id, variantId, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapSizes(RouteGroupBuilder sizes)
    {
        sizes.MapPost("/", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<AddSizeCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new AddSizeCommand(id, request.Name), cancellationToken)).ToOk());

        sizes.MapPut("/order", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                ReorderSizesRequest request,
                ICommandHandler<ReorderSizesCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ReorderSizesCommand(id, request.SizeIds), cancellationToken)).ToOk());

        sizes.MapPut("/{sizeId:guid}", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                Guid sizeId,
                RenameRequest request,
                ICommandHandler<RenameSizeCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameSizeCommand(id, sizeId, request.Name), cancellationToken)).ToOk());

        sizes.MapPut("/{sizeId:guid}/measures", async Task<Results<Ok<ProductDetails>, ProblemHttpResult>> (
                Guid id,
                Guid sizeId,
                SetMeasuresRequest request,
                ICommandHandler<SetMeasuresCommand, ProductDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(request.For(id, sizeId), cancellationToken)).ToOk());
    }
}

/// <summary>The body of saving a model's name, description and category; its id is in the path.</summary>
public sealed record UpdateProductRequest(string? Name, string? Description, Guid? CategoryId);

/// <summary>
/// The body of setting what the store sells a model for, in Rial, or null for no price; and the price the page
/// was showing (ADR 0079). The model's id is in the path.
/// </summary>
public sealed record SetProductPriceRequest(long? Amount, long? Shown);

/// <summary>
/// The body of saying how large a bag is, in whole centimetres, each null when it is not known or not there
/// (ADR 0081). The model's id, and the size's when it has sizes, are in the path.
/// </summary>
public sealed record SetMeasuresRequest(int? Width, int? Height, int? Depth, int? Strap)
{
    internal SetMeasuresCommand For(Guid productId, Guid? sizeId) => new(productId, sizeId, Width, Height, Depth, Strap);
}

/// <summary>The body of adding bags to a model; its id is in the path.</summary>
public sealed record AddVariantsRequest(IReadOnlyList<VariantToAdd>? Variants);

/// <summary>The body of putting a model's sizes in a new order: every size, once.</summary>
public sealed record ReorderSizesRequest(IReadOnlyList<Guid>? SizeIds);

/// <summary>The body of putting the photos of one of a model's bags in the store in a new order: every photo, once.</summary>
public sealed record ReorderPhotosRequest(IReadOnlyList<Guid>? PhotoIds);

/// <summary>The body of saying what a bag in the store is made of: a fabric of the list, or null for nothing.</summary>
public sealed record SetPatternFabricRequest(Guid? FabricId);

/// <summary>
/// The body of putting a bag's colours right: every colour it has, most first, at most three; empty for none
/// of the thirteen.
/// </summary>
public sealed record SetPatternColoursRequest(IReadOnlyList<ColourFamily>? Colours);
