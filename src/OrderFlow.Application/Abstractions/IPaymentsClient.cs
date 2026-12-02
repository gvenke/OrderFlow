using OrderFlow.Contracts.Payments;

namespace OrderFlow.Application.Abstractions;

public interface IPaymentsClient
{
    Task<RecordPaymentResponse> RecordAsync(
        RecordPaymentRequest request, CancellationToken cancellationToken);
}
