namespace GiftCardSystem.Api.Infrastructure.Authentication;

internal sealed record IssuedAccessToken(string Value, int ExpiresInSeconds);
