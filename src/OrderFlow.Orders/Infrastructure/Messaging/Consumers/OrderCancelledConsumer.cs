using OrderFlow.SharedInfrastructure.Persistence;
using MassTransit;
using OrderFlow.Application.Abstractions;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Infrastructure.Messaging.Consumers;

public class OrderCancelledConsumer(IOrderRepository repository, IUnitOfWork unitOfWork) : IConsumer<OrderCancelled>
{
    public async Task Consume(ConsumeContext<OrderCancelled> context)
    {
        var order = await repository.GetByCorrelationIdAsync(
            context.Message.CorrelationId,
            context.CancellationToken);

        if (order is null)
            throw new InvalidOperationException(
                "Order not found for cancellation.");

        // Idempotent handling of duplicate events.
        if (order.Status == OrderStatus.Cancelled)
            return;

        // Domain method enforces valid state transitions.
        order.Cancel();

        await unitOfWork.SaveChangesAsync(
            context.CancellationToken);
    }
}