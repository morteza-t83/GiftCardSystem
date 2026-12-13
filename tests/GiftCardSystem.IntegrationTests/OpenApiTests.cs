using System.Net;
using System.Text.Json;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class OpenApiTests
{
    [Fact]
    public async Task ReadOpenApi_ShouldDocumentAccountOperations_WhenEnvironmentIsDevelopment()
    {
        // Arrange
        using var app = new GiftCardApplication(environment: "Development");
        using var client = app.CreateClient();

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = document.RootElement;
        var components = root.GetProperty("components");
        var bearer = components.GetProperty("securitySchemes").GetProperty("Bearer");
        // Assert
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        var paths = root.GetProperty("paths");
        var login = paths.GetProperty("/api/auth/login").GetProperty("post");
        Assert.False(login.TryGetProperty("security", out _));
        Assert.Equal("#/components/schemas/LoginRequest", SchemaReference(login.GetProperty("requestBody")));
        var loginResponses = login.GetProperty("responses");
        Assert.Equal("#/components/schemas/LoginResponse", SchemaReference(loginResponses.GetProperty("200")));
        Assert.Equal("#/components/schemas/ApiError", SchemaReference(loginResponses.GetProperty("401")));

        var email = paths.GetProperty("/api/me/email").GetProperty("put");
        Assert.True(email.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Equal("#/components/schemas/EmailRequest", SchemaReference(email.GetProperty("requestBody")));
        Assert.True(email.GetProperty("responses").TryGetProperty("204", out _));

        var ui = await client.GetStringAsync("/swagger/index.html");
        Assert.Contains("Swagger UI", ui);
    }

    [Fact]
    public async Task ReadOpenApi_ShouldReturnNotFound_WhenEnvironmentIsNotDevelopment()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();

        // Act
        using var document = await client.GetAsync("/openapi/v1.json");
        using var ui = await client.GetAsync("/swagger/index.html");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, document.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ui.StatusCode);
    }

    [Fact]
    public async Task ReadOpenApi_ShouldDocumentStringStatuses_WhenCheckoutUsesEnums()
    {
        // Arrange
        using var app = new GiftCardApplication(environment: "Development");
        using var client = app.CreateClient();

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        // Assert
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var checkout = schemas.GetProperty("CheckoutResponse").GetProperty("properties");
        AssertStringEnum(schemas, checkout.GetProperty("orderStatus"), "AwaitingPayment", "Paid", "Cancelled", "AwaitingReceiptConfirmation", "Completed");
        AssertStringEnum(schemas, checkout.GetProperty("paymentStatus"), "Pending", "Succeeded", "Failed");
    }

    private static void AssertStringEnum(JsonElement schemas, JsonElement property, params string[] names)
    {
        if (property.TryGetProperty("$ref", out var reference))
        {
            property = schemas.GetProperty(reference.GetString()!.Split('/')[^1]);
        }

        Assert.Equal(names, property.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
    }

    private static string? SchemaReference(JsonElement body) =>
        body.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
}
