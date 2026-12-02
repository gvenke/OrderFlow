using System.Net.Http.Json;
using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Payments;

namespace OrderFlow.Infrastructure;

public sealed class PaymentsClient(HttpClient client) : IPaymentsClient
{
    public async Task<RecordPaymentResponse> RecordAsync(
        RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            "api/v1/payments", request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<RecordPaymentResponse>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Payments returned an empty response.");
    }
}
