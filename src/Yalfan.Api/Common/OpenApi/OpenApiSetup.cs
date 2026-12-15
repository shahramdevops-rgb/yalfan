namespace Yalfan.Api.Common.OpenApi;

/// <summary>
/// One OpenAPI document per frontend (ADR 0014): the panel's holds only the <c>/panel</c> routes,
/// the app's only the <c>/app</c> routes (ADR 0049), the store's only the <c>/store</c> routes
/// (ADR 0060), so each frontend's generated types show only its own door. The documents are served in Development and Testing only: the live API has no
/// reason to publish its own map.
/// </summary>
public static class OpenApiSetup
{
    public const string PanelDocument = "panel";

    public const string AppDocument = "app";

    public const string StoreDocument = "store";

    public const string Route = "/openapi/{documentName}.json";

    public static IServiceCollection AddApiDocuments(this IServiceCollection services)
    {
        AddDocument(services, PanelDocument, "panel/", "Yalfan panel API");
        AddDocument(services, AppDocument, "app/", "Yalfan app API");
        AddDocument(services, StoreDocument, "store/", "Yalfan store API");
        return services;
    }

    public static WebApplication MapApiDocuments(this WebApplication app)
    {
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
        {
            app.MapOpenApi(Route).AllowAnonymous();
        }

        return app;
    }

    private static void AddDocument(IServiceCollection services, string name, string routePrefix, string title) =>
        services.AddOpenApi(name, options =>
        {
            options.ShouldInclude = description =>
                description.RelativePath?.StartsWith(routePrefix, StringComparison.Ordinal) == true;

            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = title;
                document.Info.Version = "v1";

                // Each frontend calls its own origin (ADR 0014), so the document names no server.
                // Without this the file would change with the host that served it.
                document.Servers?.Clear();
                return Task.CompletedTask;
            });
        });
}
