using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Catalog;
using Yalfan.Application.Catalog.GetStorePage;
using Yalfan.Application.Catalog.PutStorePagePhoto;
using Yalfan.Application.Catalog.RemoveStorePagePhoto;
using Yalfan.Application.Catalog.WriteStoreNote;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Sales.SetPostCharge;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The workshop's own photos on the store's first page (task 11.4h, ADR 0087): the top, each group, and the
/// workshop's three steps; its texts on every bag's page (task 11.5e, ADR 0095), and what the post costs a buyer (task 12.2, ADR 0100). Every staff role may, as for the
/// bags' photos. Every change answers all the places and the texts, so the panel shows exactly what was saved; the
/// files themselves are PhotoEndpoints'.
/// </summary>
public sealed class StorePageEndpoints : IEndpointModule
{
    /// <summary>
    /// The places as the API writes them, any other a page not found. Asked of the path as text, since ASP.NET
    /// reads an enum there by its C# name alone, «Top», where every answer and the contract say «top».
    /// </summary>
    private const string Places = "^(top|group|cutting|sewing|checking)$";

    /// <summary>The texts, the same way.</summary>
    private const string Notes = "^(care|delivery|returns)$";

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var page = endpoints.MapGroup("/panel/store-page").WithTags("StorePage").RequireAuthorization(Policies.Staff);

        page.MapGet("/", async Task<Results<Ok<StorePageDetails>, ProblemHttpResult>> (
                IQueryHandler<GetStorePageQuery, StorePageDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetStorePageQuery(), cancellationToken)).ToOk());

        // Put in the place, instead of the one there; `categoryId` says which group, for a group's place alone, and
        // `replaces` which photo the page shows there, refused when another has been put in since.
        page.MapPut($"/photos/{{place:regex({Places})}}", async Task<Results<Ok<StorePageDetails>, ProblemHttpResult>> (
                string place,
                Guid? categoryId,
                Guid? replaces,
                HttpRequest request,
                ICommandHandler<PutStorePagePhotoCommand, StorePageDetails> handler,
                CancellationToken cancellationToken) =>
            {
                var picture = await PhotoUpload.ReadAsync(request, cancellationToken);
                if (picture.IsFailure)
                {
                    return Result.Failure<StorePageDetails>(picture.Error).ToOk();
                }

                var command = new PutStorePagePhotoCommand(
                    Enum.Parse<StorePagePlace>(place, ignoreCase: true), categoryId, replaces, picture.Value);
                return (await handler.Handle(command, cancellationToken)).ToOk();
            })
            .Accepts<Stream>(PhotoUpload.ContentType);

        page.MapDelete("/photos/{photoId:guid}", async Task<Results<Ok<StorePageDetails>, ProblemHttpResult>> (
                Guid photoId,
                ICommandHandler<RemoveStorePagePhotoCommand, StorePageDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RemoveStorePagePhotoCommand(photoId), cancellationToken)).ToOk());

        // The languages typed together: one left out keeps what it has, an empty one is taken off.
        page.MapPut($"/notes/{{note:regex({Notes})}}", async Task<Results<Ok<StorePageDetails>, ProblemHttpResult>> (
                string note,
                WriteStoreNoteRequest request,
                ICommandHandler<WriteStoreNoteCommand, StorePageDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new WriteStoreNoteCommand(
                        Enum.Parse<StoreNoteKind>(note, ignoreCase: true), request.Fa, request.Ar, request.En),
                    cancellationToken)).ToOk());

        page.MapPut("/post", async Task<Results<Ok<StorePageDetails>, ProblemHttpResult>> (
                SetPostChargeCommand command,
                ICommandHandler<SetPostChargeCommand, StorePageDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());
    }
}

/// <summary>The body of writing one of the store's texts: each language's, empty to take it off, or null to leave it as it is.</summary>
public sealed record WriteStoreNoteRequest(string? Fa, string? Ar, string? En);
