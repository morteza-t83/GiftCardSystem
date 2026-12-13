using System.Text.Json.Serialization;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record CheckoutRequest(
    [property: JsonRequired, JsonNumberHandling(JsonNumberHandling.Strict)] int Points);
