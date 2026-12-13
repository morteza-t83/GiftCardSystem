using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Catalog.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.UnitTests;

public sealed class CatalogAmountTests
{
    [Theory]
    [InlineData(10_000, true)]
    [InlineData(11_000, true)]
    [InlineData(10_000_000, true)]
    [InlineData(9_000, false)]
    [InlineData(10_001_000, false)]
    [InlineData(10_500, false)]
    public void Catalog_validates_amounts_against_the_inclusive_range_and_increment(int amount, bool valid)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Catalog:Minimum"] = "10000",
            ["Catalog:Maximum"] = "10000000",
            ["Catalog:Increment"] = "1000",
            ["Catalog:PresetAmounts:0"] = "100000"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddCatalogModule();
        using var provider = services.BuildServiceProvider();

        var catalog = provider.GetRequiredService<IGiftCardCatalog>();
        Assert.Equal(valid, catalog.IsValidAmount(amount));
    }
}
