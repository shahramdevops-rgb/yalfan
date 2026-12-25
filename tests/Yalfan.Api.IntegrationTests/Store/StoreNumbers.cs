using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The number a group or a print has in the store (ADR 0090), by the id the panel knows it by: no route answers the
/// two together, since the panel has no use for the number and the store must not send the id.
/// </summary>
internal static class StoreNumbers
{
    public static Task<int> GroupNumberAsync(this ApiFactory factory, Guid id) =>
        factory.ReadAsync(db => db.Categories.Where(group => group.Id == id).Select(group => group.Number).SingleAsync(Cancel));

    public static Task<int> PrintNumberAsync(this ApiFactory factory, Guid id) =>
        factory.ReadAsync(db => db.Prints.Where(print => print.Id == id).Select(print => print.Number).SingleAsync(Cancel));

    private static async Task<int> ReadAsync(this ApiFactory factory, Func<AppDbContext, Task<int>> read)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
