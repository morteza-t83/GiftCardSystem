using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Checkout;

internal sealed record CheckoutResult(CartError? Error = null, OrderInfo? Order = null,
    PaymentAttemptInfo? Attempt = null, bool StartAvailable = false, bool InsufficientPoints = false);
