namespace OrderFlow.Payments.Application.CQRS;

public record RecordOrderPaymentResult(Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status, Guid? OrderID, Guid? CorrelationId);