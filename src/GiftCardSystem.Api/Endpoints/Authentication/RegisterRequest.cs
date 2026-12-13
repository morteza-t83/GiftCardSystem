using System.ComponentModel.DataAnnotations;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal sealed record RegisterRequest(
    [property: Required, MaxLength(AccountInputRules.UsernameMaxLength)] string? Username,
    [property: Required] string? Password,
    [property: EmailAddress, MaxLength(AccountInputRules.EmailMaxLength)] string? Email);
