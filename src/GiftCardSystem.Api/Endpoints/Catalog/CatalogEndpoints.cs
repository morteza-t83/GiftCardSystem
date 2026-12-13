using GiftCardSystem.Catalog.Contracts;

namespace GiftCardSystem.Api.Endpoints.Catalog;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        app.MapGet("/api/catalog", (IGiftCardCatalog catalog) => TypedResults.Ok(catalog.Read()))
            .AllowAnonymous()
            .WithTags("Catalog")
            .WithSummary("Browse Gift Card Amounts");
    }
}
