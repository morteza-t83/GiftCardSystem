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

        var attempt = new OrderPayment(order).InitialAttempt;
        var payment = new OrderPaymentRow { OrderId = attempt.OrderId };
        payment.Attempts.Add(new PaymentAttemptRow
        {
            PaymentAttemptId = attempt.PaymentAttemptId,
            OrderId = attempt.OrderId,
            Amount = attempt.Amount,
            Status = attempt.Status
        });
        database.OrderPayments.Add(payment);
        await database.SaveChangesAsync(cancellationToken);
        return attempt;
    }

    public Task<PaymentAttemptInfo?> FindAsync(Guid attemptId, CancellationToken cancellationToken) =>
        ToInfo(database.Attempts.AsNoTracking().Where(row => row.PaymentAttemptId == attemptId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentAttemptInfo>> ListAsync(Guid[] orderIds, CancellationToken cancellationToken) =>
        await ToInfo(database.Attempts.AsNoTracking().Where(row => orderIds.Contains(row.OrderId))
            .OrderBy(row => row.PaymentAttemptId)).ToListAsync(cancellationToken);

    private static IQueryable<PaymentAttemptInfo> ToInfo(IQueryable<PaymentAttemptRow> attempts) =>
        attempts.Select(row => new PaymentAttemptInfo(row.PaymentAttemptId, row.OrderId, row.Amount, row.Status));
}
