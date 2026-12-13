using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.IntegrationTests;

internal sealed class FailPurchaseCommit(IPaymentAttempts attempts, PurchasingDbContext database, Func<bool> shouldFail,
    Func<bool>? shouldFailCheckout = null)
    : IPaymentAttempts
{
    public async Task<PaymentAttemptInfo> CreateAsync(PayableOrder order, CancellationToken cancellationToken)
    {
        var attempt = await attempts.CreateAsync(order, cancellationToken);
        if (shouldFailCheckout?.Invoke() == true)
        {
            await FailCommitAsync(cancellationToken);
        }

        return attempt;
    }

    public Task<PaymentAttemptInfo?> FindAsync(Guid attemptId, CancellationToken cancellationToken) =>
        attempts.FindAsync(attemptId, cancellationToken);

    public Task<IReadOnlyList<PaymentAttemptInfo>> ListAsync(Guid[] orderIds, CancellationToken cancellationToken) =>
        attempts.ListAsync(orderIds, cancellationToken);

    public async Task<(PaymentAttemptInfo Attempt, bool Applied)> ApplyOutcomeAsync(
        PaymentAttemptInfo attempt, PaymentStatus outcome, CancellationToken cancellationToken)
    {
        var result = await attempts.ApplyOutcomeAsync(attempt, outcome, cancellationToken);
        if (result.Applied && shouldFail())
        {
            await FailCommitAsync(cancellationToken);
        }

        return result;
    }

    private Task FailCommitAsync(CancellationToken cancellationToken) =>
        database.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE commit_probe_parent (id int PRIMARY KEY) ON COMMIT DROP;
            CREATE TEMP TABLE commit_probe_child (
                parent_id int REFERENCES commit_probe_parent(id) DEFERRABLE INITIALLY DEFERRED
            ) ON COMMIT DROP;
            INSERT INTO commit_probe_child VALUES (1);
            """, cancellationToken);
}
