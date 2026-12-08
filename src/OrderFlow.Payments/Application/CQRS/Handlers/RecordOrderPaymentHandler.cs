using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedContracts.Requests;

namespace OrderFlow.Payments.Application.CQRS;

public class RecordOrderPaymentHandler(IPaymentsClient paymentsClient)
{
    public async Task<RecordOrderPaymentResult> Handle(RecordOrderPaymentCommand command, CancellationToken cancellationToken)
    {
        var request = new RecordPaymentRequest(
            command.PaymentId, command.PaymentDesc, command.PaymentAmt, command.Status,
            command.OrderID, command.CorrelationId);
        var payment = await paymentsClient.RecordAsync(request, cancellationToken);

        return new RecordOrderPaymentResult(
            payment.PaymentId, payment.PaymentDesc, payment.PaymentAmt, payment.Status,
            command.OrderID, command.CorrelationId);
    }
}