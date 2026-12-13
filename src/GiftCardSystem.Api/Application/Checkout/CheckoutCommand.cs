namespace GiftCardSystem.Api.Application.Checkout;

internal sealed record CheckoutCommand(Guid UserId, Guid CartId, int Points);
