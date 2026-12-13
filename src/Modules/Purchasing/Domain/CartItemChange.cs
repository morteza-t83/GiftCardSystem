using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal sealed record CartItemChange(CartError? Error = null, CartItem? Before = null, CartItem? After = null);
