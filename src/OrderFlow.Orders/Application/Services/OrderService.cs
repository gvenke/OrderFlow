using OrderFlow.Application.Abstractions;
using OrderFlow.Application.CQRS;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.Services;

public class OrderService(IOrderRepository repository, CreateOrderHandler createOrderHandler, CancelOrderHandler cancelOrderHandler, UpdateOrderHandler updateOrderHandler, SubmitOrderHandler submitOrderHandler)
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

    public Task<bool> CancelAsync(int id, CancellationToken cancellationToken)
    {
        return cancelOrderHandler.Handle(
            new CancelOrderCommand(id),
            cancellationToken);
    }

    public Task<bool> UpdateAsync(int id, int quantity, CancellationToken cancellationToken)
    {
        return updateOrderHandler.Handle(
            new UpdateOrderCommand(id, quantity),
            cancellationToken);
    }

    public async Task<SubmitOrderResponse?> SubmitAsync(int id, CancellationToken cancellationToken)
    {
        var result = await submitOrderHandler.Handle(
            new SubmitOrderCommand(id),
            cancellationToken);

        if (result is null)
            return null;

        return new SubmitOrderResponse(
            result.Id,
            result.CorrelationId,
            result.Status.ToString());
    }

    //public async Task<bool> DeleteAsync(
    //    int id,
    //    CancellationToken cancellationToken)
    //{
    //    var deleted = await _repository.DeleteAsync(
    //        id, cancellationToken);

    //    if (!deleted)
    //        return false;

    //    await _unitOfWork.SaveChangesAsync(
    //        cancellationToken);

    //    return true;
    //}



    private static GetOrderResponse MapToResponse(Order order)
    {
        return new GetOrderResponse(
          order.Id,
            order.Status.ToString(),
            order.ProductId,
            order.Quantity);
    }
}