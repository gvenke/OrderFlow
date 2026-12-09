using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments.Domain;
using OrderFlow.Payments.Infrastructure.Persistence;
using OrderFlow.SharedContracts.Constants;
using OrderFlow.SharedContracts.Events;

namespace OrderFlow.Payments.Infrastructure.PaymentProviders;

public class PaymentLifecycleConsumer(PaymentsDbContext db, IConfiguration configuration, TimeProvider clock) :
    IConsumer<CaptureAuthorizedPayment>,
    IConsumer<SettleCancelledPayment>
{
    public async Task Consume(ConsumeContext<CaptureAuthorizedPayment> context)
    {
        //RequireMockProvider();
        var message = context.Message;
        var token = context.CancellationToken;
        // One authorization and one capture per order. Reuse the identifier on redelivery.
        var paymentId = message.CorrelationId;
        var payment = await db.Payments.Include(x => x.OrderPayment)
            .SingleOrDefaultAsync(x => x.PaymentId == paymentId, token);

        if (payment is null)
        {
            if (message.CaptureBefore <= clock.GetUtcNow())
            {
                await context.Publish(new PaymentCaptureFailed(message.CorrelationId, paymentId, "Authorization expired."), token);
                return;
            }

            db.Payments.Add(new Payment(paymentId, "Order payment", message.Amount,
                nameof(PaymentStatus.Captured), message.CorrelationId, message.CorrelationId));
            await db.SaveChangesAsync(token);
        }
        else if (payment.Status != nameof(PaymentStatus.Captured) ||
            payment.OrderPayment?.CorrelationId != message.CorrelationId ||
            payment.PaymentAmt != message.Amount)
        {
            await context.Publish(new PaymentCaptureFailed(message.CorrelationId, paymentId, "Payment is no longer capturable."), token);
            return;
        }

        await context.Publish(new PaymentCaptured(message.CorrelationId, paymentId), token);
    }

    public async Task Consume(ConsumeContext<SettleCancelledPayment> context)
    {
        //RequireMockProvider();
        var token = context.CancellationToken;
        var payment = await db.Payments.Include(x => x.OrderPayment)
            .SingleOrDefaultAsync(x => x.PaymentId == context.Message.CorrelationId, token);

        if (payment?.OrderPayment?.CorrelationId == context.Message.CorrelationId &&
            payment.Status == nameof(PaymentStatus.Captured))
        {
            payment.Update(payment.PaymentDesc, payment.PaymentAmt, nameof(PaymentStatus.Refunded));
            await db.SaveChangesAsync(token);
        }

        // An uncaptured mock authorization has no funds to refund or external hold to void.
        await context.Publish(new PaymentSettled(context.Message.CorrelationId), token);
    }

    //private void RequireMockProvider()
    //{
    //    if (!configuration.GetValue<bool>("Payments:EnableMockProvider"))
    //        throw new InvalidOperationException("The mock payment provider is disabled.");
    //}
}
