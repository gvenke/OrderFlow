using OrderFlow.Contracts.Payments;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Application;

public sealed record GetPaymentByIdQuery(Guid PaymentId);

public sealed class GetPaymentByIdHandler(IPaymentRepository repository)
{
    public async Task<RecordPaymentResponse> HandleAsync(
        GetPaymentByIdQuery query, CancellationToken cancellationToken)
    {
        if (query.PaymentId == Guid.Empty)
            throw new DomainValidationException("A payment ID is required.");

        var payment = await repository.FindByIdAsync(query.PaymentId, cancellationToken)
            ?? throw new KeyNotFoundException("Payment was not found.");

        return PaymentResponse.From(payment);
    }
}
