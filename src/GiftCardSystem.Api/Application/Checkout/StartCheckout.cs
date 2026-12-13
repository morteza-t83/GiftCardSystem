using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Checkout;

internal sealed class StartCheckout(IOrders orders, IPaymentAttempts attempts, ILoyaltyAccounts loyalty,
    PurchaseTransaction transaction, RecoverPaymentStart paymentStart)
{
    public async Task<CheckoutResult> ExecuteAsync(CheckoutCommand command, CancellationToken cancellationToken)
    {
        var result = await transaction.RunAsync(async () =>
        {
            var discount = loyalty.ConvertPointsToDiscount(command.Points);
            var order = await orders.StartAsync(new(command.UserId, command.CartId, command.Points, discount),
                cancellationToken);
            if (order.Order is not { } purchase)
            {
                return new CheckoutResult(Error: order.Error);
            }

            var attempt = await attempts.CreateAsync(new(purchase.OrderId, purchase.PayableAmount), cancellationToken);
            if (purchase.Points > 0 && !await loyalty.TryReserveAsync(
                    new(command.UserId, attempt.PaymentAttemptId, purchase.Points), cancellationToken))
            {
                return new CheckoutResult(InsufficientPoints: true);
            }

            return new CheckoutResult(Order: purchase, Attempt: attempt);
        }, cancellationToken, shouldCommit: result => result.Attempt is not null);

        return result.Attempt is null
            ? result
            : result with { StartAvailable = await paymentStart.TryStartAsync(result.Attempt, cancellationToken) };
    }
}
