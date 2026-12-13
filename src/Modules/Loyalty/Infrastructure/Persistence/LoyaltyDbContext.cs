using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Loyalty.Infrastructure.Persistence;

internal sealed class LoyaltyDbContext(DbContextOptions<LoyaltyDbContext> options) : DbContext(options)
{
    public DbSet<LoyaltyAccountRow> Accounts => Set<LoyaltyAccountRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("loyalty");
        modelBuilder.Entity<LoyaltyAccountRow>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(value => value.UserId);
            account.Property(value => value.UserId).ValueGeneratedNever();
        });
    }
}
