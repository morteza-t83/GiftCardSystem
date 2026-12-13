namespace GiftCardSystem.Loyalty.Infrastructure;

internal sealed record LoyaltyAccountRow(Guid UserId, int Balance, int ReservedPoints);
