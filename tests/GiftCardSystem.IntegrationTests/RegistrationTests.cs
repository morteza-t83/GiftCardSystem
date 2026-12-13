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
    public async Task Register_ShouldRollBackBothAccounts_WhenFailureFollowsTheLoyaltySave()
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
        var userId = Assert.IsType<Guid>(savedUserId);
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserAccounts>();
        var loyalty = scope.ServiceProvider.GetRequiredService<ILoyaltyAccounts>();
        Assert.Null(await users.FindAsync(userId));
        Assert.Null(await loyalty.FindAsync(userId, CancellationToken.None));
    }

    [Fact]
    public async Task Register_ShouldRejectDuplicate_WhenRegistrationsAreConcurrent()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        var registrations = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/register", new { username, Password }),
            client.PostAsJsonAsync("/api/auth/register", new { username = username.ToUpperInvariant(), Password }));

        // Assert
        using var created = Assert.Single(registrations, response => response.StatusCode == HttpStatusCode.Created);
        using var rejected = Assert.Single(registrations, response => response.StatusCode == HttpStatusCode.Conflict);
        await HttpAssertions.ErrorAsync(rejected, HttpStatusCode.Conflict, "DuplicateUsername");
    }

    [Fact]
    public async Task Register_ShouldCommitUserAndLoyaltyAccount_WhenRegistrationSucceeds()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { username, Password });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var registeredUser = await response.Content.ReadFromJsonAsync<UserInfo>();
        await using var scope = app.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<IUserAccounts>()
            .CheckCredentialsAsync(new LoginCredentials(username, Password));
        Assert.Equal(registeredUser, user);
        Assert.Equal(new LoyaltyAccountInfo(0, 0, 0),
            await scope.ServiceProvider.GetRequiredService<ILoyaltyAccounts>()
                .FindAsync(user!.UserId, CancellationToken.None));
    }

    [Fact]
    public async Task Register_ShouldRejectWeakPassword_WhenPasswordDoesNotMeetPolicy()
    {
        // Arrange
        using var app = new GiftCardApplication();
        using var client = app.CreateClient();
        var username = $"buyer-{Guid.NewGuid():N}";

        // Act
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { username, Password = "x" });

        // Assert
        await HttpAssertions.ErrorAsync(response, HttpStatusCode.BadRequest, "InvalidRegistration");
    }

    private sealed class FailAfterSavingLoyalty(ILoyaltyAccounts inner, Action<Guid> saved) : ILoyaltyAccounts
    {
        public long ConvertPointsToDiscount(int points) => inner.ConvertPointsToDiscount(points);

        public Task<bool> HasAvailablePointsAsync(Guid userId, int points, CancellationToken cancellationToken) =>
            inner.HasAvailablePointsAsync(userId, points, cancellationToken);

        public Task<bool> TryReserveAsync(ReservePointsCommand command, CancellationToken cancellationToken) =>
            inner.TryReserveAsync(command, cancellationToken);

        public Task SettleReservationAsync(SettlePointReservationCommand command, CancellationToken cancellationToken) =>
            inner.SettleReservationAsync(command, cancellationToken);

        public int CalculatePurchasePoints(long paidAmount) => inner.CalculatePurchasePoints(paidAmount);

        public Task AwardPurchasePointsAsync(Guid userId, long paidAmount, CancellationToken cancellationToken) =>
            inner.AwardPurchasePointsAsync(userId, paidAmount, cancellationToken);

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
