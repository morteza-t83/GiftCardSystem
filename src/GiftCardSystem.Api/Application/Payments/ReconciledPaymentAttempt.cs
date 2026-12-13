using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed record ReconciledPaymentAttempt(PaymentAttemptInfo Attempt, OrderStatus OrderStatus);
