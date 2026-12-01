using MassTransit;
using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Infrastructure.Consumers;

public sealed class OrderStatusChangedConsumer(IOrderNotifications notifications)
    : IConsumer<OrderStatusChanged>
{
    public Task Consume(ConsumeContext<OrderStatusChanged> context) =>
        notifications.NotifyAsync(
            context.Message.OrderId,
            context.Message.Status,
            context.CancellationToken);
}
