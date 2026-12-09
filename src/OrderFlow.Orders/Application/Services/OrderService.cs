using OrderFlow.Application.Abstractions;
using OrderFlow.Application.CQRS;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.Services;

public class OrderService(IOrderRepository repository, CreateOrderHandler createOrderHandler)
{
    public async Task<GetOrderResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(
             id, cancellationToken);

        return order is null
            ? null
            : MapToResponse(order);
    }

    public async Task<IReadOnlyList<GetOrderResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var orders = await repository.GetAllAsync(
            cancellationToken);

        return orders
            .Select(MapToResponse)
            .ToList();
    }

    public async Task<CreateOrderResponse> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await createOrderHandler.Handle(
            new CreateOrderCommand(
                request.ProductId,
                request.Quantity),
            cancellationToken);

        return new CreateOrderResponse(
            result.Id,
            result.Status.ToString()) { CorrelationId = result.CorrelationId };
    }

    public async Task<(Guid CorrelationId, OrderStatus Status)?> FindWorkflowAsync(int id, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(id, cancellationToken);
        return order is null ? null : (order.CorrelationId, order.Status);
    }

    private static GetOrderResponse MapToResponse(Order order)
    {
        return new GetOrderResponse(
          order.Id,
            order.Status.ToString(),
            order.ProductId,
            order.Quantity);
    }
}