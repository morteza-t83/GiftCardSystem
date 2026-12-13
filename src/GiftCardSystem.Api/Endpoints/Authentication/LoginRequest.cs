using System.ComponentModel.DataAnnotations;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal sealed record LoginRequest(
    [property: Required, MaxLength(AccountInputRules.UsernameMaxLength)] string? Username,
    [property: Required] string? Password);
