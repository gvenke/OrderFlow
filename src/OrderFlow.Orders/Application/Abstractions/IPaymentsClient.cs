using OrderFlow.Contracts.Requests;
using OrderFlow.Contracts.Responses;

namespace OrderFlow.Application.Abstractions;

public interface IPaymentsClient
{
    Task<RecordPaymentResponse> RecordAsync(RecordPaymentRequest request, CancellationToken cancellationToken);
}