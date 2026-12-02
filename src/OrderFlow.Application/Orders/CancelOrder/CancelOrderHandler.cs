
using OrderFlow.Application.Abstractions;
using OrderFlow.Application.Orders.CancelOrder;
using OrderFlow.Contracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.Orders;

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
                cancellationToken);
        }

        await publisher.PublishAsync(
            new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
