using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Checkout;

internal sealed class StartCheckout(IOrders orders, IPaymentAttempts attempts,
    PurchaseTransaction transaction, RecoverPaymentStart paymentStart)
{
    public async Task<CheckoutResult> ExecuteAsync(StartOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await transaction.RunAsync(async () =>
        {
            var order = await orders.StartAsync(command, cancellationToken);
            if (order.Order is not { } purchase)
            {
                return new CheckoutResult(Error: order.Error);
            }

            var attempt = await attempts.CreateAsync(new(purchase.OrderId, purchase.PayableAmount), cancellationToken);
            return new CheckoutResult(Order: purchase, Attempt: attempt);
        }, cancellationToken);

        return result.Attempt is null
            ? result
            : result with { StartAvailable = await paymentStart.TryStartAsync(result.Attempt, cancellationToken) };
    }
}
