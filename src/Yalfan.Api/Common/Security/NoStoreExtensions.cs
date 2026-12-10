namespace Yalfan.Api.Common.Security;

public static class NoStoreExtensions
{
    /// <summary>
    /// Every answer under <c>/panel</c> and <c>/app</c> tells the browser, and any proxy on the way,
    /// not to keep a copy (<c>Cache-Control: no-store</c>). Each one is personal or business data,
    /// such as the whole IBAN shown to the owner on his phone (ADR 0025), a contractor's account on
    /// his, or a login's access token (ADR 0047), and both apps keep what they need in memory, so the
    /// browser's cache only adds a place where a lost or shared phone could give it away. The header
    /// is set when the response starts, so a refusal or an error carries it too.
    /// </summary>
    public static IApplicationBuilder UseNoStore(this IApplicationBuilder app) =>
        app.Use(static (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/panel") || context.Request.Path.StartsWithSegments("/app"))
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
}
