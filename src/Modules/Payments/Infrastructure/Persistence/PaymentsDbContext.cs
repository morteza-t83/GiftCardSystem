using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Payments.Infrastructure.Persistence;

internal sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<OrderPaymentRow> OrderPayments => Set<OrderPaymentRow>();
    public DbSet<PaymentAttemptRow> Attempts => Set<PaymentAttemptRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("payments");
        modelBuilder.Entity<OrderPaymentRow>(order =>
        {
            order.ToTable("OrderPayments");
            order.HasKey(row => row.OrderId);
            order.Property(row => row.OrderId).ValueGeneratedNever();
            order.HasMany(row => row.Attempts).WithOne().HasForeignKey(row => row.OrderId);
        });
        modelBuilder.Entity<PaymentAttemptRow>(attempt =>
        {
            attempt.ToTable("PaymentAttempts");
            attempt.HasKey(row => row.PaymentAttemptId);
            attempt.Property(row => row.PaymentAttemptId).ValueGeneratedNever();
            attempt.Property(row => row.Status).HasConversion<string>();
        });
        modelBuilder.Entity<SimulatedPaymentRow>(payment =>
        {
            payment.ToTable("SimulatedPayments");
            payment.HasKey(row => row.PaymentAttemptId);
            payment.Property(row => row.PaymentAttemptId).ValueGeneratedNever();
            payment.Property(row => row.Status).HasConversion<string>();
        });
    }
}
