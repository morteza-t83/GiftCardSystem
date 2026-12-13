namespace GiftCardSystem.Loyalty.Contracts;

public interface ILoyaltyAccounts
{
    long ConvertPointsToDiscount(int points);
    Task<bool> HasAvailablePointsAsync(Guid userId, int points, CancellationToken cancellationToken);
    Task CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken);
}
