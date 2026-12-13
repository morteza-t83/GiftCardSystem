using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CatalogTests
{
    [Fact]
    public async Task Visitor_can_read_preset_amounts_and_custom_amount_rules()
    {
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/catalog"));
        var catalog = document.RootElement;

        Assert.Equal(
            new[] { 100_000, 200_000, 500_000, 1_000_000, 2_000_000, 5_000_000 },
            catalog.GetProperty("presetAmountsToman").EnumerateArray().Select(amount => amount.GetInt32()));
        Assert.Equal(10_000, catalog.GetProperty("minimumToman").GetInt32());
        Assert.Equal(10_000_000, catalog.GetProperty("maximumToman").GetInt32());
        Assert.Equal(1_000, catalog.GetProperty("incrementToman").GetInt32());
    }

    [Fact]
    public async Task Catalog_response_reflects_configured_amounts()
    {
        using var app = new GiftCardApplication();
        using var configuredApp = app.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Catalog:PresetAmountsToman:0"] = "120000",
                    ["Catalog:MinimumToman"] = "20000",
                    ["Catalog:MaximumToman"] = "8000000",
                    ["Catalog:IncrementToman"] = "2000"
                })));
        using var client = configuredApp.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/catalog"));
        var catalog = document.RootElement;

        Assert.Equal(120_000, catalog.GetProperty("presetAmountsToman")[0].GetInt32());
        Assert.Equal(20_000, catalog.GetProperty("minimumToman").GetInt32());
        Assert.Equal(8_000_000, catalog.GetProperty("maximumToman").GetInt32());
        Assert.Equal(2_000, catalog.GetProperty("incrementToman").GetInt32());
    }
}
