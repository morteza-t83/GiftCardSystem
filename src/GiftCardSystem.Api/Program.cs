using System.Data.Common;
using GiftCardSystem.Api.Application.Workflows;
using GiftCardSystem.Api.Endpoints;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Api.Infrastructure.Notifications;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Identity.Infrastructure;
using GiftCardSystem.Loyalty.Infrastructure;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<DbConnection>(services => new NpgsqlConnection(
    services.GetRequiredService<IConfiguration>().GetConnectionString("GiftCards")
    ?? throw new InvalidOperationException("Set the GiftCards connection string.")));
builder.Services.AddIdentityModule();
builder.Services.AddLoyaltyModule();
builder.Services.AddScoped<RegistrationTransaction>();
builder.Services.AddScoped<RegisterUser>();
builder.Services.AddScoped<NotifyOrderReady>();
builder.Services.AddSingleton<IOrderReadinessNotifier, DevelopmentOrderReadinessNotifier>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAuthentication(AccessTokens.Scheme).AddBearerToken();
builder.Services.AddOptions<BearerTokenOptions>(AccessTokens.Scheme)
    .Configure<TimeProvider>((options, clock) =>
    {
        options.TimeProvider = clock;
        options.BearerTokenExpiration = TimeSpan.FromHours(1);
    });
builder.Services.AddSingleton<AccessTokens>();
builder.Services.AddAuthorization();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.MigrateIdentityAsync(app.Lifetime.ApplicationStopping);
    await scope.ServiceProvider.MigrateLoyaltyAsync(app.Lifetime.ApplicationStopping);
}

app.UseApiErrors();
app.UseAuthentication();
app.UseAuthorization();
app.MapAccountEndpoints();

await app.RunAsync();

public partial class Program;
