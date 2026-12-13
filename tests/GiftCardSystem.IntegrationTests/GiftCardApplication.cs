using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace GiftCardSystem.IntegrationTests;

internal sealed class GiftCardApplication(Action<IServiceCollection>? configure = null, string environment = "Testing")
    : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("GIFTCARD_TEST_CONNECTION")
            ?? "Host=localhost;Port=5434;Database=giftcards_test;Username=giftcards;Password=giftcards");

        if (string.IsNullOrWhiteSpace(connectionString.Database) ||
            string.Equals(connectionString.Database, "giftcards", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Set GIFTCARD_TEST_CONNECTION to a dedicated test database.");
        }

        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:GiftCards"] = connectionString.ConnectionString }));
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            configure?.Invoke(services);
        });
    }

    internal sealed class TestClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
