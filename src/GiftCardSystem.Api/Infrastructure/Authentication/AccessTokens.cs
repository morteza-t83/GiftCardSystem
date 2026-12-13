using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.Extensions.Options;

namespace GiftCardSystem.Api.Infrastructure.Authentication;

internal sealed class AccessTokens(IOptionsMonitor<BearerTokenOptions> options)
{
    internal const string Scheme = BearerTokenDefaults.AuthenticationScheme;

    public IssuedAccessToken Issue(Guid userId)
    {
        var settings = options.Get(Scheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())], Scheme));
        var properties = new AuthenticationProperties
        {
            ExpiresUtc = settings.TimeProvider!.GetUtcNow() + settings.BearerTokenExpiration
        };
        var ticket = new AuthenticationTicket(principal, properties, $"{Scheme}:AccessToken");

        return new(settings.BearerTokenProtector.Protect(ticket),
            (int)settings.BearerTokenExpiration.TotalSeconds);
    }
}
