using OrderFlow.Application.Abstractions;
using OrderFlow.Application.CQRS;

namespace OrderFlow.Orders.Application.CQRS.Handlers
{
    public class GetOrderByIdHandler(IOrderRepository repository)
    {
        public async Task<GetOrderByIdResult> Handle(int orderId, CancellationToken cancellationToken)
        {
            var order = await repository.GetByIdAsync(orderId, cancellationToken);
            return new GetOrderByIdResult(order.Id, order.Status, order.ProductId, order.Quantity, order.Amount);
        }
    }
}
