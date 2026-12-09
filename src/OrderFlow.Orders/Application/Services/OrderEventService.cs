using OrderFlow.SharedInfrastructure.Persistence;
using OrderFlow.Application.Abstractions;
using OrderFlow.SharedInfrastructure.Messaging;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.Services;

public class OrderEventService(IOrderRepository repository, IUnitOfWork unitOfWork, IIntegrationEventPublisher publisher)
{
    public async Task ApplyAsync(Guid correlationId, Action<Order> transition, CancellationToken cancellationToken)
    {
        var order =
            await repository.GetByCorrelationIdForUpdateAsync(
                correlationId, cancellationToken);

        if (order is null)
            throw new KeyNotFoundException(
                $"Order not found: {correlationId}");

        var previousStatus = order.Status;
        var previousQuantity = order.Quantity;
        transition(order);
        if (order.Status != previousStatus)
        {
            await publisher.PublishAsync(
                new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()),
                cancellationToken, commitChanges: false);
        }

        if (order.Status != previousStatus || order.Quantity != previousQuantity)
            await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
