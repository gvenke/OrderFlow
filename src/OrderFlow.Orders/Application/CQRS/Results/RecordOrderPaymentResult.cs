namespace OrderFlow.Application.CQRS;

public record RecordOrderPaymentResult(Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status, Guid? OrderID, Guid? CorrelationId);
