using System.Text.Json.Serialization;
using GiftCardSystem.GiftCards.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal sealed record GiftCardIssuanceResponse(Guid OrderId, IReadOnlyList<GiftCardInfo> Cards,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReceiptConfirmationInfo? ReceiptConfirmation);
