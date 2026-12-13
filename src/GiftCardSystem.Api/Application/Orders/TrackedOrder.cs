using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed record TrackedOrder(OrderInfo Order, IReadOnlyList<PaymentAttemptInfo> PaymentAttempts,
    GiftCardIssuanceInfo? Issuance = null);
