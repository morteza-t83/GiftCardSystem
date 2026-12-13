using System.Security.Claims;
using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal static class PaymentAttemptEndpoints
{
    public const string ReconcileRoute = "ReconcilePaymentAttempt";

    public static void MapPaymentAttemptEndpoints(this WebApplication app)
    {
        var attempts = app.MapGroup("/api/payment-attempts").RequireAuthorization().WithTags("Payment Attempts");
        attempts.MapGet("/{attemptId:guid}", ReadAsync).Produces<PaymentAttemptResponse>(200).ProducesErrors(401, 404, 500);
        attempts.MapPost("/{attemptId:guid}/reconcile", ReconcileAsync).WithName(ReconcileRoute)
            .Produces<PaymentAttemptResponse>(200).ProducesErrors(401, 404, 500);
    }

    private static async Task<IResult> ReadAsync(Guid attemptId, ClaimsPrincipal actor,
        TrackOrders tracking, CancellationToken cancellationToken) =>
        ToResult(await tracking.FindAttemptAsync(actor.GetUserId(), attemptId, cancellationToken));

    private static async Task<IResult> ReconcileAsync(Guid attemptId, ClaimsPrincipal actor,
        ReconcilePaymentAttempt reconcile, CancellationToken cancellationToken) =>
        ToResult(await reconcile.ExecuteAsync(actor.GetUserId(), attemptId, cancellationToken));

    private static IResult ToResult(PaymentAttemptInfo? attempt) =>
        attempt is null
            ? ApiErrors.Result(404, "PaymentAttemptNotFound", "The payment attempt was not found.")
            : Results.Ok(attempt.ToResponse());
}
