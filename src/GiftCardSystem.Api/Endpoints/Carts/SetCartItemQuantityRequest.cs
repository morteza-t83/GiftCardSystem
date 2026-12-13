using System.Text.Json.Serialization;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record SetCartItemQuantityRequest(
    [property: JsonRequired, JsonNumberHandling(JsonNumberHandling.Strict)] int Quantity);
