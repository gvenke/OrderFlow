using OrderFlow.Contracts.Payments;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Application;

public sealed record UpdatePaymentCommand(Guid PaymentId, UpdatePaymentRequest Request);

public sealed class UpdatePaymentHandler(IPaymentRepository repository)
{
    public async Task<RecordPaymentResponse> HandleAsync(
        UpdatePaymentCommand command, CancellationToken cancellationToken)
    {
        if (command.PaymentId == Guid.Empty)
            throw new DomainValidationException("A payment ID is required.");

        var payment = await repository.FindForUpdateAsync(command.PaymentId, cancellationToken)
            ?? throw new KeyNotFoundException("Payment was not found.");

        var request = command.Request;
        payment.Update(request.PaymentDesc, request.PaymentAmt, request.Status);
        await repository.SaveChangesAsync(cancellationToken);
        return PaymentResponse.From(payment);
    }
}
