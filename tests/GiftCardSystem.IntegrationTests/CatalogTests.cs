using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CatalogTests
{
    [Fact]
    public async Task ReadCatalog_ShouldReturnConfiguredDefaults_WhenVisitorRequestsCatalog()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/catalog"));
        var catalog = document.RootElement;

        // Assert
        Assert.Equal(
            new[] { 100_000, 200_000, 500_000, 1_000_000, 2_000_000, 5_000_000 },
            catalog.GetProperty("presetAmounts").EnumerateArray().Select(amount => amount.GetInt32()));
        Assert.Equal(10_000, catalog.GetProperty("minimum").GetInt32());
        Assert.Equal(10_000_000, catalog.GetProperty("maximum").GetInt32());
        Assert.Equal(1_000, catalog.GetProperty("increment").GetInt32());
    }

    [Fact]
    public async Task ReadCatalog_ShouldReturnConfiguredValues_WhenCatalogSettingsOverrideDefaults()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var configuredApp = app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Catalog:PresetAmounts:0"] = "120000",
                    ["Catalog:Minimum"] = "20000",
                    ["Catalog:Maximum"] = "8000000",
                    ["Catalog:Increment"] = "2000"
                })));
        using var client = configuredApp.CreateClient();

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/catalog"));
        var catalog = document.RootElement;

        // Assert
        Assert.Equal(120_000, catalog.GetProperty("presetAmounts")[0].GetInt32());
        Assert.Equal(20_000, catalog.GetProperty("minimum").GetInt32());
        Assert.Equal(8_000_000, catalog.GetProperty("maximum").GetInt32());
        Assert.Equal(2_000, catalog.GetProperty("increment").GetInt32());
    }
}
