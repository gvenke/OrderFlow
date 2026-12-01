
using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Events;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.Orders;

public class OrderEventService
{
    private readonly IOrderRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _publisher;

    public OrderEventService(
        IOrderRepository repository,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher publisher)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
    }

    public async Task ApplyAsync(
        Guid correlationId,
        Action<Order> transition,
        CancellationToken cancellationToken)
    {
        var order =
            await _repository.GetByCorrelationIdForUpdateAsync(
                correlationId, cancellationToken);

        if (order is null)
            throw new KeyNotFoundException(
                $"Order not found: {correlationId}");

        var previousStatus = order.Status;
        transition(order);
        if (order.Status == previousStatus)
            return;

        await _publisher.PublishAsync(
            new OrderStatusChanged(order.CorrelationId, order.Id, order.Status.ToString()), cancellationToken);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);
    }
}
