using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal sealed record IssueOrderResponse(OrderStatus OrderStatus, GiftCardIssuanceResponse Issuance);
