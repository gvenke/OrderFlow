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
            command.Quantity,
            command.Amount);

        await repository.AddAsync(
            order, cancellationToken);

        // Save the order and its workflow event together.
        await publisher.PublishAsync(
            new OrderCreated(order.CorrelationId, order.ProductId, order.Quantity, order.Amount),
            cancellationToken, commitChanges: false);

        await unitOfWork.SaveChangesAsync(
            cancellationToken);

        return new CreateOrderResult(
            order.Id,
            order.CorrelationId,
            order.Status, order.Amount);
    }
}