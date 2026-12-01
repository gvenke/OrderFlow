
using OrderFlow.Application.Abstractions;
using OrderFlow.Application.Orders.CreateOrder;
using OrderFlow.Domain.Orders;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Application.Orders;

public class CreateOrderHandler
{
    private readonly IOrderRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _publisher;

    public CreateOrderHandler(
        IOrderRepository repository,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher publisher)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
    }

    public async Task<CreateOrderResult> Handle(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        var order = Order.Create(
            command.ProductId,
            command.Quantity);

        await _repository.AddAsync(
            order, cancellationToken);

        // Adding to cart starts reservation. Save the order and its outbox event together.
        await _publisher.PublishAsync(
            new OrderReservationRequested(order.CorrelationId, order.ProductId, order.Quantity),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return new CreateOrderResult(
            order.Id,
            order.CorrelationId,
            order.Status);
    }
}
