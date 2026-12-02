using OrderFlow.Contracts.Payments;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Application;

public sealed record GetPaymentByOrderIdQuery(Guid OrderId);

public sealed class GetPaymentByOrderIdHandler(IPaymentRepository repository)
{
    public async Task<RecordPaymentResponse> HandleAsync(
        GetPaymentByOrderIdQuery query, CancellationToken cancellationToken)
    {
        if (query.OrderId == Guid.Empty)
            throw new DomainValidationException("An order ID is required.");

        var payments = await repository.FindByOrderIdAsync(query.OrderId, cancellationToken);
        return payments.Count switch
        {
            0 => throw new KeyNotFoundException("No payment was found for the order."),
            1 => PaymentResponse.From(payments[0]),
            _ => throw new BusinessRuleException("More than one payment is linked to the order.")
        };
    }
}
