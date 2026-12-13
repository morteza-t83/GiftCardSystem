using System.Text.Json.Serialization;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record AddCartItemRequest(
    [property: JsonRequired, JsonNumberHandling(JsonNumberHandling.Strict)] int Amount,
    [property: JsonRequired, JsonNumberHandling(JsonNumberHandling.Strict)] int Quantity);
