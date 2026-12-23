namespace OrderFlow.SharedContracts.Responses;

public record CreateOrderResponse(
    int Id,
    string Status)
{
    public Guid CorrelationId { get; init; }
}

public record GetOrderResponse(
    int Id,
    string Status,
    Guid ProductId,
    int Quantity);

public record SubmitOrderResponse(
    int Id,
    Guid CorrelationId,
    string Status);

public record RecordPaymentResponse(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status);

public record GetProductResponse(
    Guid ProductId,
    string Name,
    decimal UnitPrice);

public record LoginResponse(
    string UserName, DateTimeOffset LoginTime, IReadOnlyCollection<string> Roles);