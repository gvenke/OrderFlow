namespace OrderFlow.Payments.Application.CQRS;

public record RecordOrderPaymentCommand(Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status, Guid? OrderID = null, Guid? CorrelationId = null);