namespace OrderFlow.Contracts.Payments;

public sealed record RecordPaymentRequest(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status);

public sealed record UpdatePaymentRequest(string PaymentDesc, decimal PaymentAmt, string Status);

public sealed record RecordPaymentResponse(
    Guid PaymentId, string PaymentDesc, decimal PaymentAmt, string Status);
