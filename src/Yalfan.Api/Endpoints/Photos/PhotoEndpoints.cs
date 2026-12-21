using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Application.Catalog;

namespace Yalfan.Api.Endpoints.Photos;

/// <summary>
/// The bags' photos as files, <c>/photos/{id}/{width}.avif</c> and <c>.jpg</c> (ADR 0067). Open to
/// anyone, because an <c>&lt;img&gt;</c> cannot send a login and the photos are made to be shown; a
/// photo not in the store yet has an address nobody can guess, and only the panel gives it. Kept by a
/// browser for a year, since what is at an address never changes. No door's document names them.
/// </summary>
public sealed class PhotoEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        Map("{width:int}.avif", PhotoFormat.Avif, "image/avif");
        Map("{width:int}.jpg", PhotoFormat.Jpeg, "image/jpeg");

        void Map(string file, PhotoFormat format, string contentType) =>
            endpoints.MapGet($"/photos/{{id:guid}}/{file}", Results<PhysicalFileHttpResult, NotFound> (
                    Guid id,
                    int width,
                    IPhotoFiles files,
                    HttpResponse response) =>
                {
                    if (files.Find(id, width, format) is not { } path)
                    {
                        response.Headers.CacheControl = "no-store";
                        return TypedResults.NotFound();
                    }

                    response.Headers.CacheControl = "public, max-age=31536000, immutable";
                    return TypedResults.PhysicalFile(path, contentType);
                })
                .AllowAnonymous()
                .ExcludeFromDescription();
    }
}
