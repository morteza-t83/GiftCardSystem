namespace GiftCardSystem.Api.Endpoints.Authentication;

internal sealed record LoginResponse(string TokenType, string AccessToken, int ExpiresIn);
