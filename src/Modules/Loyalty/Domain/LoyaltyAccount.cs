namespace GiftCardSystem.Loyalty.Domain;

internal sealed class LoyaltyAccount(Guid userId, int balance = 0, int reservedPoints = 0)
{
    public Guid UserId { get; } = userId;
    public int Balance { get; private set; } = balance;
    public int ReservedPoints { get; private set; } = reservedPoints;
    public int AvailablePoints => Balance - ReservedPoints;

    public PointReservation? TryReserve(Guid paymentAttemptId, int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(points);
        if (points > AvailablePoints)
        {
            return null;
        }

        ReservedPoints += points;
        return new(paymentAttemptId, points, PointReservationStatus.Reserved);
    }

    public PointReservation Settle(PointReservation reservation, bool succeeded)
    {
        if (reservation.Status != PointReservationStatus.Reserved)
        {
            return reservation;
        }

        if (reservation.Points <= 0 || reservation.Points > ReservedPoints)
        {
            throw new InvalidOperationException("The reservation must be covered by the account's reserved points.");
        }

        ReservedPoints -= reservation.Points;
        if (succeeded)
        {
            Balance -= reservation.Points;
        }

        return reservation with { Status = succeeded ? PointReservationStatus.Consumed : PointReservationStatus.Released };
    }

    public void AwardPurchasePoints(long paidAmount) =>
        Balance = checked(Balance + LoyaltyPoint.ForPurchase(paidAmount));
}
