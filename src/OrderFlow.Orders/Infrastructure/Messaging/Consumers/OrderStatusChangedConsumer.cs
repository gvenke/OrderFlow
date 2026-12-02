using MassTransit;
using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Infrastructure.Messaging.Consumers;

public class OrderStatusChangedConsumer(IOrderNotifications notifications)
    : IConsumer<OrderStatusChanged>
{
    public Task Consume(ConsumeContext<OrderStatusChanged> context)
    {
        return notifications.NotifyAsync(
            context.Message.OrderId,
            context.Message.Status,
            context.CancellationToken);
    }
}
