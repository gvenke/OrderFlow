using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments.Application;
using OrderFlow.Payments.Domain;

namespace OrderFlow.Payments.Infrastructure;

public class PaymentRepository(PaymentsDbContext db) : IPaymentRepository
{
    public async Task<Payment> GetOrAddAsync(Payment payment, CancellationToken cancellationToken)
    {
        var existing = await FindByIdAsync(payment.PaymentId, cancellationToken);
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
            db.Entry(payment).State = EntityState.Detached;
            var inserted = await FindByIdAsync(payment.PaymentId, cancellationToken);
            if (inserted is null)
                throw;

            return inserted;
        }
    }

    public async Task<IReadOnlyList<Payment>> FindByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await db.OrderPayments.AsNoTracking()
            .Where(link => link.OrderId == orderId)
            .Select(link => link.Payment)
            .Take(2)
            .ToListAsync(cancellationToken);
    }

    public Task<Payment?> FindForUpdateAsync(Guid paymentId, CancellationToken cancellationToken) =>
        db.Payments.SingleOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);

    public Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken);
}
