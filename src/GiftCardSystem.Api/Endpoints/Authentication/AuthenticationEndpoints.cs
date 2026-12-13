using GiftCardSystem.Api.Application.Registration;
using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal static class AuthenticationEndpoints
{
    public static void MapAuthenticationEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Authentication");
        auth.MapPost("/register", RegisterAsync)
            .ValidateRequest<RegisterRequest>(AuthenticationRequestValidators.ValidateRegistration)
            .WithSummary("Register a user and create their Loyalty Account")
            .Produces<UserInfo>(201)
            .ProducesErrors(400, 409, 415, 500);
        auth.MapPost("/login", LoginAsync)
            .ValidateRequest<LoginRequest>(AuthenticationRequestValidators.ValidateLogin)
            .WithSummary("Log in with a username and password")
            .Produces<LoginResponse>(200)
            .ProducesErrors(400, 401, 415, 500);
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
            ? AuthenticationErrors.InvalidCredentials()
            : Results.Ok(tokens.Issue(user.UserId).ToResponse());
    }
}
