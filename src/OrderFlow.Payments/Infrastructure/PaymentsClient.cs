using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;


namespace OrderFlow.Payments.Infrastructure;

public class PaymentsClient(HttpClient client) : IPaymentsClient
{
    public async Task<RecordPaymentResponse> RecordAsync(RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            "api/v1/payments", request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<RecordPaymentResponse>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Payments returned an empty response.");
    }
}