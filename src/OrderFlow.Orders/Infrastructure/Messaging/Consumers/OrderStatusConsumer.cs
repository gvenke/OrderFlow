using OrderFlow.Domain.Orders;
using MassTransit;
using OrderFlow.Application.Services;
using OrderFlow.SharedContracts.Events;

namespace OrderFlow.Infrastructure.Messaging.Consumers;

public class OrderStatusConsumer(OrderEventService service) :
    IConsumer<OrderProcessingStarted>,
    IConsumer<OrderCompleted>,
    IConsumer<OrderShippingStarted>,
    IConsumer<OrderQuantityUpdateRequested>,
    IConsumer<OrderShippingFailed>,
    IConsumer<OrderFailed>,
    IConsumer<OrderCancelled>
{
    public async Task Consume(ConsumeContext<OrderProcessingStarted> context)
    {
        await service.ApplyAsync(
            context.Message.CorrelationId,
            order => order.StartProcessing(),
            context.CancellationToken);

        await context.Publish(new OrderProcessingRecorded(context.Message.CorrelationId), context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderQuantityUpdateRequested> context)
    {
        return service.ApplyAsync(context.Message.CorrelationId, order =>
        {
            if (order.Status == OrderStatus.Draft)
                order.UpdateQuantity(context.Message.Quantity);
        }, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<OrderShippingStarted> context) =>
        service.ApplyAsync(context.Message.CorrelationId, order => order.StartShipping(), context.CancellationToken);

    public Task Consume(ConsumeContext<OrderShippingFailed> context) =>
        service.ApplyAsync(context.Message.CorrelationId, order => order.FailShipping(), context.CancellationToken);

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
            order => order.Fail(),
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