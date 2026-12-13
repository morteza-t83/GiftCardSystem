using GiftCardSystem.Loyalty.Domain;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Loyalty.Infrastructure;

internal sealed class LoyaltyDbContext(DbContextOptions<LoyaltyDbContext> options) : DbContext(options)
{
    public DbSet<LoyaltyAccount> Accounts => Set<LoyaltyAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("loyalty");
        modelBuilder.Entity<LoyaltyAccount>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(value => value.UserId);
            account.Property(value => value.UserId).ValueGeneratedNever();
        });
    }
}
