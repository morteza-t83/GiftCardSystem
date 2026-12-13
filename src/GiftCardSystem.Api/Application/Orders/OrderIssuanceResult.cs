using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed record OrderIssuanceResult(OrderStatus OrderStatus, GiftCardIssuanceInfo? Issuance, bool Created = false);
