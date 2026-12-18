using OrderFlow.Application.Abstractions;
using OrderFlow.Application.CQRS;

namespace OrderFlow.Orders.Application.CQRS.Handlers
{
    public class GetOrderWorkflowStateHandler(IOrderRepository repository)
    {
        public async Task<GetOrderWorkflowStateResult> Handle(int orderId, CancellationToken cancellationToken)
        {
            var order = await repository.GetByIdAsync(orderId, cancellationToken);
            return new GetOrderWorkflowStateResult(order.CorrelationId, order.Status);
        }
    }
}
