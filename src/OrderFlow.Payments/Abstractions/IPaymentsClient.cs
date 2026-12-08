using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;

namespace OrderFlow.Payments.Abstractions;

public interface IPaymentsClient
{
    Task<RecordPaymentResponse> RecordAsync(RecordPaymentRequest request, CancellationToken cancellationToken);
}