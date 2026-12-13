namespace GiftCardSystem.Loyalty.Contracts;

public interface ILoyaltyAccounts
{
    Task CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken);
}
