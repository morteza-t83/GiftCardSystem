namespace GiftCardSystem.Api.Application.Carts;

internal sealed record QuoteCartCommand(Guid UserId, Guid CartId, int Points);
