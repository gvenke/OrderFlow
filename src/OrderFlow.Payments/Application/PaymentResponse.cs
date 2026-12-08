using OrderFlow.SharedContracts.Responses;
using OrderFlow.Payments.Domain;

namespace OrderFlow.Payments.Application;

internal static class PaymentResponse
{
    public static RecordPaymentResponse From(Payment payment) =>
        new(payment.PaymentId, payment.PaymentDesc, payment.PaymentAmt, payment.Status);
}