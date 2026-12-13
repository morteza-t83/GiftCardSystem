namespace GiftCardSystem.Api.Endpoints.Responses;

internal sealed record LoginResponse(string TokenType, string AccessToken, int ExpiresIn);
