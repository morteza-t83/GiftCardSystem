namespace GiftCardSystem.Purchasing.Contracts;

public enum CartError
{
    CartNotFound,
    CartItemNotFound,
    CartPaymentInProgress,
    InvalidGiftCardAmount,
    InvalidQuantity,
    CartQuantityLimitExceeded,
    DiscountCapExceeded,
    CartEmpty
}
