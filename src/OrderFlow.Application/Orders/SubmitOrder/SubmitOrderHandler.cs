
using OrderFlow.Application.Abstractions;
using OrderFlow.Application.Orders.SubmitOrder;
using OrderFlow.Contracts.Events;


namespace OrderFlow.Application.Orders;

public class SubmitOrderHandler
{
    private readonly IOrderRepository _repository;
    private readonly IIntegrationEventPublisher _publisher;
    private readonly IUnitOfWork _unitOfWork;

    public SubmitOrderHandler(
        IOrderRepository repository,
        IIntegrationEventPublisher publisher,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _publisher = publisher;
        _unitOfWork = unitOfWork;
    }

    public async Task<SubmitOrderResult?> Handle(
        SubmitOrderCommand command,
        CancellationToken cancellationToken)
    {
        var order = await _repository.GetByIdForUpdateAsync(
            command.Id,
            cancellationToken);

        if (order is null)
            return null;

        // A retried submit returns the saved status without staging another event.
        if (order.Submit())
        {
            await _publisher.PublishAsync(
                new OrderCheckoutSubmitted(order.CorrelationId), cancellationToken);
            await _publisher.PublishAsync(
                new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()), cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new SubmitOrderResult(
            order.Id,
            order.CorrelationId,
            order.Status);
    }
}
