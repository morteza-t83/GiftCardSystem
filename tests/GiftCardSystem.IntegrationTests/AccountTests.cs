using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AccountTests
{
    private const string Password = "Example!Password123";

    [Fact]
    public async Task ReadAccount_ShouldReturnUser_WhenBearerTokenHasNotExpired()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);

        await AuthorizeAsync(client, user.Username);
        app.Clock.UtcNow += TimeSpan.FromMinutes(59);

        // Act
        using var response = await client.GetAsync("/api/me");

        // Assert
        Assert.Equal(user, await response.Content.ReadFromJsonAsync<UserInfo>());
    }

    [Fact]
    public async Task ReadAccount_ShouldReturnUnauthorized_WhenBearerTokenHasExpired()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        await AuthorizeAsync(client, user.Username);
        app.Clock.UtcNow += TimeSpan.FromHours(1);

        // Act
        using var response = await client.GetAsync("/api/me");

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.Unauthorized, "AuthenticationRequired");
    }

    [Fact]
    public async Task ReadAccount_ShouldIgnoreRequestedUserId_WhenQueryNamesAnotherUser()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        var other = await RegisterAsync(client, "other@example.com");
        await AuthorizeAsync(client, user.Username);

        // Act
        var account = await client.GetFromJsonAsync<UserInfo>($"/api/me?userId={other.UserId}");

        // Assert
        Assert.Equal(user, account);
    }

    [Fact]
    public async Task SetEmail_ShouldRemoveEmail_WhenAddressIsNull()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        await AuthorizeAsync(client, user.Username);
        const string address = "updated@example.com";

        // Act
        using var response = await client.PutAsJsonAsync("/api/me/email", new { email = address });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(user with { Email = address }, await client.GetFromJsonAsync<UserInfo>("/api/me"));
    }

    [Fact]
    public async Task SetEmail_ShouldUpdateEmail_WhenAddressIsValid()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        await AuthorizeAsync(client, user.Username);
        // Act
        using var response = await client.PutAsJsonAsync("/api/me/email", new { email = "original@example.com" });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(user with { Email = "original@example.com" }, await client.GetFromJsonAsync<UserInfo>("/api/me"));
    }

    [Fact]
    public async Task SetEmail_ShouldReturnBadRequest_WhenAddressIsInvalid()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        await AuthorizeAsync(client, user.Username);

        // Act
        using var response = await client.PutAsJsonAsync("/api/me/email", new { email = "invalid" });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidEmail");
    }

    private static async Task<UserInfo> RegisterAsync(HttpClient client, string? email = null)
    {
        var username = $"buyer-{Guid.NewGuid():N}";
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { username, Password, email });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UserInfo>())!;
    }

    private static async Task AuthorizeAsync(HttpClient client, string username)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { username, Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var token = body.RootElement;
        Assert.Equal("Bearer", token.GetProperty("tokenType").GetString());
        Assert.Equal(3600, token.GetProperty("expiresIn").GetInt32());
        Assert.False(token.TryGetProperty("refreshToken", out _));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token.GetProperty("accessToken").GetString());
    }

}
