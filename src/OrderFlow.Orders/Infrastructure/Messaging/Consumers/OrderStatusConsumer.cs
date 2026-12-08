using MassTransit;
using OrderFlow.Application.Services;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Infrastructure.Messaging.Consumers;

public class OrderStatusConsumer(OrderEventService service) :
    IConsumer<OrderProcessingStarted>,
    IConsumer<OrderReadyForPayment>,
    IConsumer<OrderCompleted>,
    IConsumer<OrderFailed>,
    IConsumer<OrderCancelled>
{
    public Task Consume(ConsumeContext<OrderProcessingStarted> context)
    {
        return service.ApplyAsync(
            context.Message.CorrelationId,
            order => order.StartProcessing(),
            context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderReadyForPayment> context)
    {
        return service.ApplyAsync(
            context.Message.CorrelationId,
            order => order.MarkAwaitingPayment(),
            context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderCompleted> context)
    {
        return service.ApplyAsync(
            context.Message.CorrelationId,
            order => order.Complete(),
            context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderFailed> context)
    {
        return service.ApplyAsync(
            context.Message.CorrelationId,
            order =>
            {
                // At this stage, OrderFailed means Inventory rejected the reservation.
                // If cancellation raced with rejection, there is no stock to release.
                if (order.Status == OrderStatus.Cancelling)
                    order.MarkCancelled();
                else if (order.Status != OrderStatus.Cancelled)
                    order.Fail();
            },
            context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderCancelled> context)
    {
        return service.ApplyAsync(
            context.Message.CorrelationId,
            order => order.MarkCancelled(),
            context.CancellationToken);
    }
}