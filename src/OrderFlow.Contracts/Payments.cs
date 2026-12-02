namespace OrderFlow.Contracts.Payments;

public record RecordPaymentRequest(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status, Guid? OrderID = null, Guid? CorrelationId = null);

public record UpdatePaymentRequest(string PaymentDesc, decimal PaymentAmt, string Status);

public record RecordPaymentResponse(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status);

public enum PaymentStatus
{
    Authorized,
    Captured,
    Rejected
}
