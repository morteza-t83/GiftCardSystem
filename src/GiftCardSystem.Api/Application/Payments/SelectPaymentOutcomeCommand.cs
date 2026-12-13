using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed record SelectPaymentOutcomeCommand(Guid UserId, Guid AttemptId, PaymentStatus Outcome);
