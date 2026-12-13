using System.Security.Claims;
using GiftCardSystem.Api.Application.Workflows;
using GiftCardSystem.Api.Endpoints.Mapping;
using GiftCardSystem.Api.Endpoints.Requests;
using GiftCardSystem.Api.Endpoints.Responses;
using GiftCardSystem.Api.Endpoints.Validation;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.Api.Endpoints;

internal static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Authentication");
        auth.MapPost("/register", RegisterAsync)
            .ValidateRequest<RegisterRequest>(AccountRequestValidators.ValidateRegistration)
            .WithSummary("Register a user and create their Loyalty Account")
            .Produces<UserInfo>(201)
            .ProducesErrors(400, 409, 415, 500);
        auth.MapPost("/login", LoginAsync)
            .ValidateRequest<LoginRequest>(AccountRequestValidators.ValidateLogin)
            .WithSummary("Log in with a username and password")
            .Produces<LoginResponse>(200)
            .ProducesErrors(400, 401, 415, 500);

        var account = app.MapGroup("/api/me").RequireAuthorization().WithTags("Account");
        account.MapGet("", ReadAccountAsync)
            .WithSummary("Get the authenticated user's profile")
            .Produces<UserInfo>(200)
            .ProducesErrors(401, 404, 500);
        account.MapPut("/email", SetEmailAsync)
            .ValidateRequest<EmailRequest>(AccountRequestValidators.ValidateEmailUpdate)
            .WithSummary("Set or remove the notification email")
            .WithDescription("Set the email field to an address, or set it to null to remove the address.")
            .Produces(204)
            .ProducesErrors(400, 401, 404, 409, 415, 500);
        account.MapGet("/loyalty", ReadLoyaltyAsync)
            .WithSummary("Get the authenticated user's Loyalty Account")
            .Produces<LoyaltyAccountInfo>(200)
            .ProducesErrors(401, 404, 500);
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request, RegisterUser registration, CancellationToken cancellationToken)
    {
        var result = await registration.ExecuteAsync(request.ToCommand(), cancellationToken);
        return result.User is { } user ? Results.Created("/api/me", user) : result.Error!.ToHttpResult();
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, IUserAccounts users, AccessTokens tokens)
    {
        var user = await users.CheckCredentialsAsync(request.ToCredentials());
        return user is null
            ? ApiErrors.InvalidCredentials()
            : Results.Ok(tokens.Issue(user.UserId).ToResponse());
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

    private static RouteHandlerBuilder ProducesErrors(this RouteHandlerBuilder route, params int[] statusCodes)
    {
        foreach (var statusCode in statusCodes)
        {
            route.Produces<ApiError>(statusCode);
        }

        return route;
    }
}
