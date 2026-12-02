
using OrderFlow.Domain.Orders;

namespace OrderFlow.Application.CQRS;

public record SubmitOrderResult(
    int Id,
    Guid CorrelationId,
    OrderStatus Status);
