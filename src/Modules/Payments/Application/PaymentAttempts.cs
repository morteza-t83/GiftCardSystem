using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Payments.Domain;
using GiftCardSystem.Payments.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Payments.Application;

internal sealed class PaymentAttempts(PaymentsDbContext database) : IPaymentAttempts
{
    public async Task<PaymentAttemptInfo> CreateAsync(PayableOrder order, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Creating a payment attempt requires the Checkout transaction.");
        }

        var payment = await LockOrderPaymentAsync(order.OrderId, cancellationToken);
        PaymentStatus[] outcomes = payment is null
            ? []
            : await database.Attempts.Where(row => row.OrderId == order.OrderId)
                .Select(row => row.Status).Distinct().ToArrayAsync(cancellationToken);
        var attempt = new OrderPayment(order.OrderId).StartAttempt(order.PayableAmount, outcomes);
        if (payment is null)
        {
            database.OrderPayments.Add(new OrderPaymentRow { OrderId = order.OrderId });
        }

        database.Attempts.Add(new PaymentAttemptRow
        {
            PaymentAttemptId = attempt.PaymentAttemptId,
            OrderId = attempt.OrderId,
            Amount = attempt.Amount,
            Status = attempt.Status
        });
        await database.SaveChangesAsync(cancellationToken);
        return new(attempt.PaymentAttemptId, attempt.OrderId, attempt.Amount, attempt.Status);
    }

    public Task<PaymentAttemptInfo?> FindAsync(Guid attemptId, CancellationToken cancellationToken) =>
        ToInfo(database.Attempts.AsNoTracking().Where(row => row.PaymentAttemptId == attemptId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentAttemptInfo>> ListAsync(Guid[] orderIds, CancellationToken cancellationToken) =>
        await ToInfo(database.Attempts.AsNoTracking().Where(row => orderIds.Contains(row.OrderId))
            .OrderBy(row => row.PaymentAttemptId)).ToListAsync(cancellationToken);

    public async Task<(PaymentAttemptInfo Attempt, bool Applied)> ApplyOutcomeAsync(
        PaymentAttemptInfo attempt, PaymentStatus outcome, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Applying a payment outcome requires a transaction.");
        }

        var payment = await LockOrderPaymentAsync(attempt.OrderId, cancellationToken);
        var persisted = await FindAsync(attempt.PaymentAttemptId, cancellationToken);
        if (payment is null || persisted is null || persisted.OrderId != attempt.OrderId || persisted.Amount != attempt.Amount)
        {
            throw new InvalidOperationException("The payment attempt changed before its outcome could be applied.");
        }

        var paymentAttempt = new PaymentAttempt(persisted.PaymentAttemptId, persisted.OrderId, persisted.Amount,
            persisted.Status);
        var recorded = new OrderPayment(payment.OrderId).ApplyOutcome(paymentAttempt, outcome);
        if (recorded.Status == persisted.Status)
        {
            return (persisted, false);
        }

        await database.Attempts.Where(row => row.PaymentAttemptId == persisted.PaymentAttemptId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, recorded.Status), cancellationToken);
        return (persisted with { Status = recorded.Status }, true);
    }

    private async Task<OrderPaymentRow?> LockOrderPaymentAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var matches = await database.OrderPayments.FromSql($"""
            SELECT * FROM payments."OrderPayments" WHERE "OrderId" = {orderId} FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return matches.SingleOrDefault();
    }

    private static IQueryable<PaymentAttemptInfo> ToInfo(IQueryable<PaymentAttemptRow> attempts) =>
        attempts.Select(row => new PaymentAttemptInfo(row.PaymentAttemptId, row.OrderId, row.Amount, row.Status));
}
