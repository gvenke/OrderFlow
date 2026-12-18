using OrderFlow.Application.Abstractions;
using OrderFlow.Application.CQRS;
using OrderFlow.Domain.Orders;
using System.Collections.Immutable;

namespace OrderFlow.Orders.Application.CQRS.Handlers
{
    public class GetAllOrdersHandler(IOrderRepository repository)
    {
        public async Task<IReadOnlyList<GetOrderByIdResult>> Handle(CancellationToken cancellationToken)
        {
            var orders = await repository.GetAllAsync(cancellationToken);
            return [.. orders.Select(x => new GetOrderByIdResult(x.Id, x.Status, x.ProductId, x.Quantity, x.Amount))];     
        }
    }
}
