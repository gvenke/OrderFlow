using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.CQRS;

public record CreateOrderResult(
    int Id,
    Guid CorrelationId,
    OrderStatus Status,
    decimal Amount);

public record GetOrderByIdResult(int Id, OrderStatus Status, Guid ProductId, int Quantity, decimal Amount);

public record GetOrderWorkflowStateResult(Guid CorrelationId, OrderStatus Status);
