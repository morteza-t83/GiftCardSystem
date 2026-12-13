using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Loyalty.Infrastructure.Persistence;

internal sealed class LoyaltyDbContext(DbContextOptions<LoyaltyDbContext> options) : DbContext(options)
{
    public DbSet<LoyaltyAccountRow> Accounts => Set<LoyaltyAccountRow>();

    public DbSet<PointReservationRow> PointReservations => Set<PointReservationRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("loyalty");
        modelBuilder.Entity<LoyaltyAccountRow>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(value => value.UserId);
            account.Property(value => value.UserId).ValueGeneratedNever();
        });
        modelBuilder.Entity<PointReservationRow>(reservation =>
        {
            reservation.ToTable("PointReservations");
            reservation.HasKey(value => value.PaymentAttemptId);
            reservation.Property(value => value.PaymentAttemptId).ValueGeneratedNever();
            reservation.HasOne<LoyaltyAccountRow>().WithMany().HasForeignKey(value => value.UserId);
        });
    }
}
