using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.CQRS;

public record CreateOrderResult(
    int Id,
    Guid CorrelationId,
    OrderStatus Status);