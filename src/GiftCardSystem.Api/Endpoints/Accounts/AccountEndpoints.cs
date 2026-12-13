using System.Security.Claims;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.Api.Endpoints.Accounts;

internal static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        var account = app.MapGroup("/api/me").RequireAuthorization().WithTags("Account");
        account.MapGet("", ReadAccountAsync)
            .WithSummary("Get the authenticated user's profile")
            .Produces<UserInfo>(200)
            .ProducesErrors(401, 404, 500);
        account.MapPut("/email", SetEmailAsync)
            .ValidateRequest<EmailRequest>(EmailRequestValidator.Validate)
            .WithSummary("Set or remove the notification email")
            .WithDescription("Set the email field to an address, or set it to null to remove the address.")
            .Produces(204)
            .ProducesErrors(400, 401, 404, 409, 415, 500);
        account.MapGet("/loyalty", ReadLoyaltyAsync)
            .WithSummary("Get the authenticated user's Loyalty Account")
            .Produces<LoyaltyAccountInfo>(200)
            .ProducesErrors(401, 404, 500);
    }

    private static async Task<IResult> ReadAccountAsync(ClaimsPrincipal actor, IUserAccounts users)
    {
        var user = await users.FindAsync(actor.GetUserId());
        return user is null ? ApiErrors.Result(404, "UserNotFound", "The user was not found.") : Results.Ok(user);
    }

    private static async Task<IResult> SetEmailAsync(EmailRequest request, ClaimsPrincipal actor, IUserAccounts users)
    {
        var error = await users.SetEmailAsync(request.ToCommand(actor));
        return error is null ? Results.NoContent() : error.ToHttpResult();
    }

    private static async Task<IResult> ReadLoyaltyAsync(
        ClaimsPrincipal actor, ILoyaltyAccounts loyalty, CancellationToken cancellationToken)
    {
        var account = await loyalty.FindAsync(actor.GetUserId(), cancellationToken);
        return account is null
            ? ApiErrors.Result(404, "LoyaltyAccountNotFound", "The loyalty account was not found.")
            : Results.Ok(account);
    }
}
