namespace GiftCardSystem.Loyalty.Domain;

internal static class LoyaltyPoint
{
    public static int ForPurchase(long paidAmount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(paidAmount);
        return checked((int)(paidAmount / 5_000));
    }

    public static long ToDiscount(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        return points * 100L;
    }
}
