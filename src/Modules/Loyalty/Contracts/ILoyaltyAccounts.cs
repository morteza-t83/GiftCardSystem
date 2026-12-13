namespace GiftCardSystem.Loyalty.Contracts;

public interface ILoyaltyAccounts
{
    long ConvertPointsToDiscount(int points);
    Task CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken);
}
