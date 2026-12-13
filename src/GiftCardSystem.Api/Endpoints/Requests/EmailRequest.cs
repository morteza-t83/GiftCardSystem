using System.ComponentModel.DataAnnotations;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Requests;

internal sealed record EmailRequest([property: EmailAddress, MaxLength(AccountInputRules.EmailMaxLength)] string? Email);
