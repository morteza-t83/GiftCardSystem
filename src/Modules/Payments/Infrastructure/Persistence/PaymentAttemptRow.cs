using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Infrastructure.Persistence;

internal sealed class PaymentAttemptRow
{
    public Guid PaymentAttemptId { get; init; }
    public Guid OrderId { get; init; }
    public long Amount { get; init; }
    public PaymentStatus Status { get; init; }
}
