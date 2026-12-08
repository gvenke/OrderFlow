using OrderFlow.SharedInfrastructure.Persistence;
using OrderFlow.Application.Abstractions;
using OrderFlow.SharedInfrastructure.Messaging;
using OrderFlow.Domain.Orders;
using OrderFlow.SharedContracts.Events;

namespace OrderFlow.Application.CQRS;

public class CreateOrderHandler(IOrderRepository repository, IUnitOfWork unitOfWork, IIntegrationEventPublisher publisher)
{
    public async Task<CreateOrderResult> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        var order = Order.Create(
            command.ProductId,
            command.Quantity);

        await repository.AddAsync(
            order, cancellationToken);

        // Adding to cart starts reservation. Save the order and its outbox event together.
        await publisher.PublishAsync(
            new OrderReservationRequested(order.CorrelationId, order.ProductId, order.Quantity),
            cancellationToken, commitChanges: false);

        await unitOfWork.SaveChangesAsync(
            cancellationToken);

        return new CreateOrderResult(
            order.Id,
            order.CorrelationId,
            order.Status);
    }
}