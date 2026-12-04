using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments.Domain;

namespace OrderFlow.Payments.Infrastructure.Persistence;

public class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options)
    : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OrderPayment> OrderPayments => Set<OrderPayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        var payment = modelBuilder.Entity<Payment>();
        payment.ToTable("Payments", "dbo");
        payment.HasKey(x => x.PaymentId).HasName("PK_Payments");
        payment.Property(x => x.PaymentId).ValueGeneratedNever();
        payment.Property(x => x.PaymentDesc).HasMaxLength(50).IsRequired();
        payment.Property(x => x.PaymentAmt).HasPrecision(18, 2);
        payment.Property(x => x.Status).HasMaxLength(20).IsUnicode(false).IsRequired();

        var orderPayment = modelBuilder.Entity<OrderPayment>();
        orderPayment.ToTable("OrderPayments", "dbo");
        orderPayment.HasKey(x => x.PaymentId).HasName("PK_OrderPayments");
        orderPayment.Property(x => x.PaymentId).HasColumnName("PaymentID").ValueGeneratedNever();
        orderPayment.Property(x => x.OrderId).HasColumnName("OrderID");
        orderPayment.Property(x => x.CorrelationId).HasColumnName("CorrelationID");
        orderPayment.HasOne(x => x.Payment)
            .WithOne(x => x.OrderPayment)
            .HasForeignKey<OrderPayment>(x => x.PaymentId)
            .HasConstraintName("FK_OrderPayments_Payments_PaymentID")
            .OnDelete(DeleteBehavior.NoAction);
    }
}