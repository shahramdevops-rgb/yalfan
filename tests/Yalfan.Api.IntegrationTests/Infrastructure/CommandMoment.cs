using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Runs something of the test's right before one command of a request reaches the database, so
/// another request's save lands at a chosen moment of it, where sending both at once leaves the
/// moment to luck (task 3.9e). EF sends its queries and its saves alike as readers, so that is all it counts.
/// </summary>
internal sealed class CommandMoment : DbCommandInterceptor
{
    private Func<Task> _meanwhile = () => Task.CompletedTask;
    private int _left;

    /// <summary>The command it ran before; null when the request sent fewer commands.</summary>
    public string? Command { get; private set; }

    /// <summary>The same API on the same database, its requests' commands watched; its background work is not.</summary>
    public WebApplicationFactory<Program> Watch(ApiFactory factory) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Jwt:SigningKey", factory.Services.GetRequiredService<IConfiguration>()["Jwt:SigningKey"]);
            builder.ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>((provider, options) =>
            {
                if (provider.GetRequiredService<IHttpContextAccessor>().HttpContext is not null)
                {
                    options.AddInterceptors(this);
                }
            }));
        });

    /// <summary>Waits for the command of this number, 1 for the first from now, and runs this before it, once.</summary>
    public void Before(int number, Func<Task> meanwhile)
    {
        Command = null;
        _meanwhile = meanwhile;
        _left = number;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (--_left == 0)
        {
            Command = command.CommandText;
            await _meanwhile();
        }

        return result;
    }
}
