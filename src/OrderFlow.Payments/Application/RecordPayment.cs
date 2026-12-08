using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Payments.Domain;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Application;

public interface IPaymentRepository
{
    Task<IReadOnlyList<Payment>> FindByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);
    Task<Payment?> FindByIdAsync(Guid paymentId, CancellationToken cancellationToken);
    Task<Payment?> FindForUpdateAsync(Guid paymentId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<Payment> GetOrAddAsync(Payment payment, CancellationToken cancellationToken);
}

public record RecordPaymentCommand(RecordPaymentRequest Request);

public class RecordPaymentHandler(IPaymentRepository repository)
{
    public async Task<RecordPaymentResponse> HandleAsync(RecordPaymentCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var submitted = new Payment(
            request.PaymentId, request.PaymentDesc, request.PaymentAmt, request.Status,
            request.OrderID, request.CorrelationId);
        var payment = await repository.GetOrAddAsync(submitted, cancellationToken);

        if (payment.PaymentDesc != request.PaymentDesc ||
            payment.PaymentAmt != request.PaymentAmt ||
            payment.Status != request.Status ||
            payment.OrderPayment?.OrderId != request.OrderID ||
            payment.OrderPayment?.CorrelationId != request.CorrelationId)
        {
            throw new BusinessRuleException("The payment ID already has a different record.");
        }

        return PaymentResponse.From(payment);
    }
}