using GiftCardSystem.Loyalty.Domain;

namespace GiftCardSystem.Loyalty.Infrastructure.Persistence;

internal sealed record PointReservationRow(
    Guid PaymentAttemptId, Guid UserId, int Points, PointReservationStatus Status);
