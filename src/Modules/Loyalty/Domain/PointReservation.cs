namespace GiftCardSystem.Loyalty.Domain;

internal sealed record PointReservation(Guid PaymentAttemptId, int Points, PointReservationStatus Status);
