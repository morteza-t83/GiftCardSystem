using System.Net;
using System.Net.Http.Json;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class RegistrationTests
{
    private const string Password = "Example!Password123";

    [Fact]
    public async Task Registration_commits_user_and_zero_balance_loyalty_account()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { username, Password });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/me", response.Headers.Location?.OriginalString);
        await using var fresh = app.Services.CreateAsyncScope();
        var user = await fresh.ServiceProvider.GetRequiredService<IUserAccounts>()
            .CheckCredentialsAsync(new LoginCredentials(username, Password));
        Assert.NotNull(user);
        Assert.Equal(username, user.Username);
        Assert.Null(user.Email);
        var loyalty = await fresh.ServiceProvider.GetRequiredService<ILoyaltyAccounts>()
            .FindAsync(user.UserId, CancellationToken.None);
        Assert.Equal(new LoyaltyAccountInfo(0, 0, 0), loyalty);
    }

    [Fact]
    public async Task Registration_rolls_back_both_saves_when_loyalty_fails_before_commit()
    {
        // Arrange
        Guid? savedUserId = null;
        using var app = new GiftCardApplication(services =>
        {
            var implementation = services.Single(service => service.ServiceType == typeof(ILoyaltyAccounts));
            services.Replace(ServiceDescriptor.Scoped<ILoyaltyAccounts>(provider => new FailAfterSavingLoyalty(
                (ILoyaltyAccounts)ActivatorUtilities.CreateInstance(provider, implementation.ImplementationType!),
                userId => savedUserId = userId)));
        });
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { username, Password });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.InternalServerError, "UnexpectedError");
        Assert.NotNull(savedUserId);
        await using var fresh = app.Services.CreateAsyncScope();
        Assert.Null(await fresh.ServiceProvider.GetRequiredService<IUserAccounts>().FindAsync(savedUserId.Value));
        Assert.Null(await fresh.ServiceProvider.GetRequiredService<ILoyaltyAccounts>()
            .FindAsync(savedUserId.Value, CancellationToken.None));
    }

    [Fact]
    public async Task Registration_rejects_concurrent_duplicates_and_invalid_input()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        using var invalid = await client.PostAsJsonAsync("/api/auth/register", new { username, Password = "x" });
        await HttpAssertions.ErrorAsync(invalid, HttpStatusCode.BadRequest, "InvalidRegistration");

        var registrations = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/register", new { username, Password }),
            client.PostAsJsonAsync("/api/auth/register", new { username = username.ToUpperInvariant(), Password }));
        // Assert
        using var created = Assert.Single(registrations, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(registrations, response => response.StatusCode == HttpStatusCode.Conflict);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.Conflict, "DuplicateUsername");
    }

    private sealed class FailAfterSavingLoyalty(ILoyaltyAccounts inner, Action<Guid> saved) : ILoyaltyAccounts
    {
        public async Task CreateAsync(Guid userId, CancellationToken cancellationToken)
        {
            await inner.CreateAsync(userId, cancellationToken);
            saved(userId);
            throw new InvalidOperationException("Simulated failure before the registration commit.");
        }

        public Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken) =>
            inner.FindAsync(userId, cancellationToken);
    }
}
