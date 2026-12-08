using OrderFlow.SharedInfrastructure.Persistence;
using OrderFlow.Application.Abstractions;
using OrderFlow.SharedInfrastructure.Messaging;
using OrderFlow.SharedContracts.Events;


namespace OrderFlow.Application.CQRS;

public class SubmitOrderHandler(IOrderRepository repository, IIntegrationEventPublisher publisher, IUnitOfWork unitOfWork)
{
    public async Task<SubmitOrderResult?> Handle(SubmitOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdForUpdateAsync(
            command.Id,
            cancellationToken);

        if (order is null)
            return null;

        // A retried submit returns the saved status without staging another event.
        if (order.Submit())
        {
            await publisher.PublishAsync(
                new OrderCheckoutSubmitted(order.CorrelationId), cancellationToken, commitChanges: false);
            await publisher.PublishAsync(
                new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()), cancellationToken, commitChanges: false);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new SubmitOrderResult(
            order.Id,
            order.CorrelationId,
            order.Status);
    }
}