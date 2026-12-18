using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments.Application;
using OrderFlow.Payments.Domain;

namespace OrderFlow.Payments.Infrastructure.Persistence;

public class PaymentRepository(PaymentsDbContext db) : IPaymentRepository
{
    public async Task<Payment> GetOrAddAsync(Payment payment, CancellationToken cancellationToken)
    {
        var existing = await FindWithOrderLinkAsync(payment.PaymentId, cancellationToken);
        if (existing is not null)
            return existing;

        db.Payments.Add(payment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return payment;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            if (payment.OrderPayment is { } link)
                db.Entry(link).State = EntityState.Detached;
            db.Entry(payment).State = EntityState.Detached;
            var inserted = await FindWithOrderLinkAsync(payment.PaymentId, cancellationToken);
            if (inserted is null)
                throw;

            return inserted;
        }
    }

    private Task<Payment?> FindWithOrderLinkAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        return db.Payments.AsNoTracking().Include(payment => payment.OrderPayment)
            .FirstOrDefaultAsync(payment => payment.PaymentId == paymentId, cancellationToken);
    }

    public async Task<IReadOnlyList<Payment>> FindByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await db.OrderPayments.AsNoTracking()
            .Where(link => link.OrderId == orderId)
            .Select(link => link.Payment)
            .Take(2)
            .ToListAsync(cancellationToken);
    }

    public async Task<Payment> FindForUpdateAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.Payments.FirstOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken) ?? throw new KeyNotFoundException($"Payment {paymentId} was not found.");

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);

    public async Task<Payment> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken) ?? throw new KeyNotFoundException($"Payment {paymentId} was not found.");
}