using OrderFlow.Contracts.Requests;
using System.Text.Json;

namespace OrderFlow.Application.Abstractions
{
    public interface IPaymentConverter
    {
        Task<RecordPaymentRequest> ConvertToRequest(JsonElement data, CancellationToken cancellationToken);
    }
}