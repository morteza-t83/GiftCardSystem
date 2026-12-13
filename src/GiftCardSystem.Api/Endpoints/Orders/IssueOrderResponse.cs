using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Orders;

internal sealed record IssueOrderResponse(OrderStatus OrderStatus, GiftCardIssuanceInfo Issuance);
