using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GiftCardSystem.Api.Application.Notifications;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AccountTests
{
    private const string Password = "Example!Password123";

    [Fact]
    public async Task Bearer_token_authenticates_the_user_for_exactly_one_hour()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);

        // Act
        using var wrong = await client.PostAsJsonAsync("/api/auth/login", new { user.Username, Password = "wrong" });
        await HttpAssertions.ErrorAsync(wrong, HttpStatusCode.Unauthorized, "InvalidCredentials");
        using var missing = await client.GetAsync("/api/me");
        await HttpAssertions.ErrorAsync(missing, HttpStatusCode.Unauthorized, "AuthenticationRequired");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        using var invalid = await client.GetAsync("/api/me/loyalty");
        await HttpAssertions.ErrorAsync(invalid, HttpStatusCode.Unauthorized, "AuthenticationRequired");

        await AuthorizeAsync(client, user.Username);
        app.Clock.UtcNow += TimeSpan.FromMinutes(59);
        // Assert
        Assert.Equal(user, await client.GetFromJsonAsync<UserInfo>("/api/me"));
        Assert.Equal(new LoyaltyAccountInfo(0, 0, 0),
            await client.GetFromJsonAsync<LoyaltyAccountInfo>("/api/me/loyalty"));

        app.Clock.UtcNow += TimeSpan.FromMinutes(1);
        using var expired = await client.GetAsync("/api/me");
        await HttpAssertions.ErrorAsync(expired, HttpStatusCode.Unauthorized, "AuthenticationRequired");
    }

    [Fact]
    public async Task Notification_email_follows_the_token_owner_and_can_be_removed()
    {
        // Arrange
        var notifier = new RecordingNotifier();
        using var app = new GiftCardApplication(services =>
            services.Replace(ServiceDescriptor.Singleton<IOrderReadinessNotifier>(notifier)));
        using var client = app.CreateClient();
        var user = await RegisterAsync(client);
        var other = await RegisterAsync(client, "other@example.com");
        await AuthorizeAsync(client, user.Username);

        Assert.Equal(user, await client.GetFromJsonAsync<UserInfo>($"/api/me?userId={other.UserId}"));

        using var invalid = await client.PutAsJsonAsync("/api/me/email", new { email = "invalid" });
        await HttpAssertions.ErrorAsync(invalid, HttpStatusCode.BadRequest, "InvalidEmail");
        using var malformed = await client.PutAsync("/api/me/email", new StringContent("{", Encoding.UTF8, "application/json"));
        await HttpAssertions.ErrorAsync(malformed, HttpStatusCode.BadRequest, "InvalidRequest");

        const string address = "updated@example.com";
        using var updated = await client.PutAsJsonAsync("/api/me/email", new { email = address, userId = other.UserId });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(user with { Email = address }, await client.GetFromJsonAsync<UserInfo>("/api/me"));

        var orderId = Guid.NewGuid();
        await SendReadinessAsync(app, user.UserId, orderId);
        Assert.Equal(new OrderReadinessMessage(address, $"/api/orders/{orderId}"), Assert.Single(notifier.Sent));

        using var removed = await client.PutAsJsonAsync("/api/me/email", new { email = (string?)null });
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(user, await client.GetFromJsonAsync<UserInfo>("/api/me"));
        await SendReadinessAsync(app, user.UserId, orderId);
        Assert.Single(notifier.Sent);

        await AuthorizeAsync(client, other.Username);
        Assert.Equal(other, await client.GetFromJsonAsync<UserInfo>("/api/me"));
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

    private static async Task SendReadinessAsync(GiftCardApplication app, Guid userId, Guid orderId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotifyOrderReady>().ExecuteAsync(new(userId, orderId));
    }

    private sealed class RecordingNotifier : IOrderReadinessNotifier
    {
        public List<OrderReadinessMessage> Sent { get; } = [];
        public void Send(OrderReadinessMessage message) => Sent.Add(message);
    }
}
