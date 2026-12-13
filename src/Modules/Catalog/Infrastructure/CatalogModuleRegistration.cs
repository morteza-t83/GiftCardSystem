using GiftCardSystem.Catalog.Application;
using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Catalog.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GiftCardSystem.Catalog.Infrastructure;

public static class CatalogModuleRegistration
{
    public static void AddCatalogModule(this IServiceCollection services)
    {
        services.AddOptions<CatalogOptions>()
            .BindConfiguration("Catalog")
            .Validate(options => GiftCardAmountRules.HasValidAmounts(options.ToInfo()),
                "Catalog must specify an aligned, positive range and valid preset amounts.")
            .ValidateOnStart();

        services.AddSingleton<IGiftCardCatalog>(provider =>
            new GiftCardCatalog(provider.GetRequiredService<IOptions<CatalogOptions>>().Value.ToInfo()));
    }
}
