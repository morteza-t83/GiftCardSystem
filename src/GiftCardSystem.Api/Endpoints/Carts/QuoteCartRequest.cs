using System.Text.Json.Serialization;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal sealed record QuoteCartRequest(
    [property: JsonRequired, JsonNumberHandling(JsonNumberHandling.Strict)] int Points);
