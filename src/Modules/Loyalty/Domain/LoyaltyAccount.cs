namespace GiftCardSystem.Loyalty.Domain;

internal sealed class LoyaltyAccount(Guid userId, int balance = 0, int reservedPoints = 0)
{
    public Guid UserId { get; } = userId;
    public int Balance { get; private set; } = balance;
    public int ReservedPoints { get; private set; } = reservedPoints;
    public int AvailablePoints => Balance - ReservedPoints;

    public bool TryReserve(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(points);
        if (points > AvailablePoints)
        {
            return false;
        }

        ReservedPoints += points;
        return true;
    }

    public PointReservationStatus Settle(int points, PointReservationStatus status, bool succeeded)
    {
        if (status != PointReservationStatus.Reserved)
        {
            return status;
        }

        ReservedPoints -= points;
        if (succeeded)
        {
            Balance -= points;
            return PointReservationStatus.Consumed;
        }

        return PointReservationStatus.Released;
    }
}
