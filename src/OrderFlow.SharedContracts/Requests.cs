namespace OrderFlow.SharedContracts.Requests;

public record CreateOrderRequest(
    Guid ProductId,
    int Quantity,
    decimal Amount);

public record UpdateOrderRequest(
    int Quantity);

public record RecordPaymentRequest(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status, Guid? OrderID = null, Guid? CorrelationId = null);

public record UpdatePaymentRequest(string PaymentDesc, decimal PaymentAmt, string Status);

public record UpdateInventoryRequest(Guid ProductId, int Quantity);