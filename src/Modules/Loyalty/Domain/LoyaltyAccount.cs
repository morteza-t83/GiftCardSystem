namespace GiftCardSystem.Loyalty.Domain;

internal sealed class LoyaltyAccount(Guid userId)
{
    public Guid UserId { get; private set; } = userId;
    public int Balance { get; private set; }
    public int ReservedPoints { get; private set; }
    public int AvailablePoints => Balance - ReservedPoints;
}
