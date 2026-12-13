using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Contracts.Registration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RequestValidationTests
{
    [Theory]
    [InlineData("{}", HttpStatusCode.BadRequest, "InvalidRegistration")]
    [InlineData("""{"username":" ","password":"Example!Password123"}""",
        HttpStatusCode.BadRequest, "InvalidRegistration")]
    [InlineData("""{"username":"buyer","password":"Example!Password123","email":"invalid"}""",
        HttpStatusCode.BadRequest, "InvalidEmail")]
    [InlineData("""{"username":5}""", HttpStatusCode.BadRequest, "InvalidRequest")]
    [InlineData("null", HttpStatusCode.BadRequest, "InvalidRequest")]
    public async Task Register_ShouldRejectInvalidRequest_WhenInputIsInvalid(
        string body, HttpStatusCode status, string code)
    {
        // Arrange
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Scoped<IUserAccounts, UnreachableUserAccounts>()));
        using var client = app.CreateClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync("/api/auth/register", content);

        // Assert
        await HttpAssertions.ErrorAsync(response, status, code);
    }

    [Theory]
    [InlineData("{}", HttpStatusCode.Unauthorized, "InvalidCredentials")]
    [InlineData("""{"username":"buyer","password":""}""",
        HttpStatusCode.Unauthorized, "InvalidCredentials")]
    public async Task Login_ShouldRejectInvalidRequest_WhenCredentialsAreInvalid(
        string body, HttpStatusCode status, string code)
    {
        // Arrange
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Scoped<IUserAccounts, UnreachableUserAccounts>()));
        using var client = app.CreateClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PostAsync("/api/auth/login", content);

        // Assert
        await HttpAssertions.ErrorAsync(response, status, code);
    }

    [Fact]
    public async Task SetEmail_ShouldRejectRequest_WhenAddressIsTooLong()
    {
        // Arrange
        var user = new UserInfo(Guid.NewGuid(), "buyer", null);
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Scoped<IUserAccounts>(_ => new UnreachableUserAccounts(user))));
        using var client = app.CreateClient();

        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { user.Username, Password = "Example!Password123" });
        login.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token.RootElement.GetProperty("accessToken").GetString());

        // Act
        using var response = await client.PutAsJsonAsync("/api/me/email", new { email = new string('a', 256) + "@example.com" });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidEmail");
    }

    private sealed class UnreachableUserAccounts(UserInfo? authenticatedUser = null) : IUserAccounts
    {
        public Task<RegistrationResult> RegisterAsync(RegisterUserCommand command) =>
            throw new InvalidOperationException("The request reached account registration.");

        public Task<UserInfo?> CheckCredentialsAsync(LoginCredentials credentials) =>
            authenticatedUser is null
                ? throw new InvalidOperationException("The request reached credential verification.")
                : Task.FromResult<UserInfo?>(authenticatedUser);

        public Task<UserInfo?> FindAsync(Guid userId) => throw new NotSupportedException();

        public Task<AccountError?> SetEmailAsync(SetNotificationEmailCommand command) => throw new NotSupportedException();
    }
}
