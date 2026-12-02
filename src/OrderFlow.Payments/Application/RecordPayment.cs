using OrderFlow.Contracts.Payments;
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

public sealed record RecordPaymentCommand(RecordPaymentRequest Request);

public sealed class RecordPaymentHandler(IPaymentRepository repository)
{
    public async Task<RecordPaymentResponse> HandleAsync(
        RecordPaymentCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var payment = await repository.GetOrAddAsync(
            new Payment(request.PaymentId, request.PaymentDesc, request.PaymentAmt, request.Status),
            cancellationToken);

        if (payment.PaymentDesc != request.PaymentDesc ||
            payment.PaymentAmt != request.PaymentAmt ||
            payment.Status != request.Status)
        {
            throw new BusinessRuleException("The payment ID already has a different record.");
        }

        return PaymentResponse.From(payment);
    }
}
