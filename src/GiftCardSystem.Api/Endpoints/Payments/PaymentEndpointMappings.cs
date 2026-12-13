using System.Security.Claims;
using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal static class PaymentEndpointMappings
{
    public static PaymentAttemptResponse ToResponse(this PaymentAttemptInfo attempt) =>
        new(attempt.PaymentAttemptId, attempt.OrderId, attempt.Status, attempt.Amount);

    public static SimulatedOutcomeResponse ToResponse(this SimulatedPayment payment) =>
        new(payment.PaymentAttemptId, payment.Status);

    public static ReconciliationResponse ToResponse(this ReconciledPaymentAttempt result) =>
        new(result.Attempt.PaymentAttemptId, result.Attempt.OrderId, result.Attempt.Status, result.Attempt.Amount,
            result.OrderStatus, result.OrderStatus is OrderStatus.AwaitingReceiptConfirmation or OrderStatus.Completed,
            result.Attempt.Status == PaymentStatus.Succeeded && result.OrderStatus == OrderStatus.Paid);

    public static SelectPaymentOutcomeCommand ToCommand(
        this SimulatedOutcomeRequest request, ClaimsPrincipal actor, Guid attemptId) =>
        new(actor.GetUserId(), attemptId, request.Outcome);
}
