using System.Security.Claims;
using GiftCardSystem.Api.Application.Workflows;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.Api.Endpoints;

internal static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        app.MapPost("/api/auth/register", RegisterAsync);
        app.MapPost("/api/auth/login", LoginAsync);

        var account = app.MapGroup("/api/me").RequireAuthorization();
        account.MapGet("", ReadAccountAsync);
        account.MapPut("/email", SetEmailAsync);
        account.MapGet("/loyalty", ReadLoyaltyAsync);
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request, RegisterUser registration, CancellationToken cancellationToken)
    {
        var result = await registration.ExecuteAsync(request.Username, request.Password, request.Email, cancellationToken);
        return result.User is { } user ? Results.Created("/api/me", user) : AccountFailure(result.Error!);
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, IUserAccounts users, AccessTokens tokens)
    {
        var user = await users.CheckCredentialsAsync(request.Username, request.Password);
        return user is null
            ? ApiErrors.Result(401, "InvalidCredentials", "The username or password is incorrect.")
            : Results.Ok(tokens.Issue(user.UserId));
    }

    private static async Task<IResult> ReadAccountAsync(ClaimsPrincipal actor, IUserAccounts users)
    {
        var user = await users.FindAsync(ActorId(actor));
        return user is null ? ApiErrors.Result(404, "UserNotFound", "The user was not found.") : Results.Ok(user);
    }

    private static async Task<IResult> SetEmailAsync(EmailRequest request, ClaimsPrincipal actor, IUserAccounts users)
    {
        var error = await users.SetEmailAsync(ActorId(actor), request.Email);
        return error is null ? Results.NoContent() : AccountFailure(error);
    }

    private static async Task<IResult> ReadLoyaltyAsync(
        ClaimsPrincipal actor, ILoyaltyAccounts loyalty, CancellationToken cancellationToken)
    {
        var account = await loyalty.FindAsync(ActorId(actor), cancellationToken);
        return account is null
            ? ApiErrors.Result(404, "LoyaltyAccountNotFound", "The loyalty account was not found.")
            : Results.Ok(account);
    }

    private static Guid ActorId(ClaimsPrincipal actor) => Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static IResult AccountFailure(AccountError error) =>
        ApiErrors.Result(error.Code switch
        {
            "UserNotFound" => 404,
            "DuplicateUsername" or "AccountChanged" => 409,
            _ => 400
        }, error.Code, error.Message);

    private sealed record RegisterRequest(string? Username, string? Password, string? Email);
    private sealed record LoginRequest(string? Username, string? Password);
    private sealed record EmailRequest(string? Email);
}
