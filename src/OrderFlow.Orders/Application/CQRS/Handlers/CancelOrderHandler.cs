using OrderFlow.SharedInfrastructure.Persistence;
using OrderFlow.Application.Abstractions;
using OrderFlow.SharedInfrastructure.Messaging;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.CQRS;

public class CancelOrderHandler(IOrderRepository repository, IIntegrationEventPublisher publisher, IUnitOfWork unitOfWork)
{
    public async Task<bool> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdForUpdateAsync(
               command.Id, cancellationToken);

        if (order is null)
            return false;

        var previousStatus = order.Status;
        order.Cancel();

        if (previousStatus == order.Status)
            return true;

        if (order.Status == OrderStatus.Cancelling)
        {
            await publisher.PublishAsync(
                new OrderCancellationRequested(order.CorrelationId),
                cancellationToken, commitChanges: false);
        }

        await publisher.PublishAsync(
            new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()), cancellationToken, commitChanges: false);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}