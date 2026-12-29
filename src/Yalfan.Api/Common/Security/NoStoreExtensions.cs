namespace Yalfan.Api.Common.Security;

public static class NoStoreExtensions
{
    /// <summary>
    /// Every answer under <c>/panel</c>, <c>/app</c> and <c>/customer</c> tells the browser, and any proxy on the way,
    /// not to keep a copy (<c>Cache-Control: no-store</c>). Each one is personal or business data,
    /// such as the whole IBAN shown to the owner on his phone (ADR 0025), a contractor's account on
    /// his, a login's access token (ADR 0047) or a customer's session (ADR 0099), and both apps keep what they need in memory, so the
    /// browser's cache only adds a place where a lost or shared phone could give it away. The header
    /// is set when the response starts, so a refusal or an error carries it too.
    /// </summary>
    public static IApplicationBuilder UseNoStore(this IApplicationBuilder app) =>
        app.Use(static (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/panel")
                || context.Request.Path.StartsWithSegments("/app")
                || context.Request.Path.StartsWithSegments("/customer"))
            {
                context.Response.OnStarting(
                    static state =>
                    {
                        ((HttpResponse)state).Headers.CacheControl = "no-store";
                        return Task.CompletedTask;
                    },
                    context.Response);
            }

            return next(context);
        });

    /// <summary>
    /// How long a found answer of the store's door may be kept: a change in the panel shows in the
    /// store within about a minute (ADR 0060 point 19).
    /// </summary>
    public const string StoreCacheControl = "public, max-age=60";

    /// <summary>
    /// Every answer under <c>/store</c> (ADR 0060 point 19): a found one may be kept for a minute by
    /// the store's server or a cache on the way, since it is the public catalog; anything else, a
    /// refusal, a route that does not exist or an error, is <c>no-store</c>, so a model just turned on
    /// is never hidden behind a kept "not found". By the path, as for the other doors, so an address
    /// no route matches carries it too.
    /// </summary>
    public static IApplicationBuilder UseStoreCaching(this IApplicationBuilder app) =>
        app.Use(static (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/store"))
            {
                context.Response.OnStarting(
                    static state =>
                    {
                        var response = (HttpResponse)state;
                        response.Headers.CacheControl = response.StatusCode == StatusCodes.Status200OK ? StoreCacheControl : "no-store";
                        return Task.CompletedTask;
                    },
                    context.Response);
            }

            return next(context);
        });
}
