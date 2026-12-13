namespace GiftCardSystem.Loyalty.Domain;

internal sealed class LoyaltyAccount(Guid userId, int balance = 0, int reservedPoints = 0)
{
    public Guid UserId { get; } = userId;
    public int Balance { get; } = balance;
    public int ReservedPoints { get; } = reservedPoints;
    public int AvailablePoints => Balance - ReservedPoints;
}
