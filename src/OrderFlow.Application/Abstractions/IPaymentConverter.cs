using OrderFlow.Contracts.Payments;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OrderFlow.Application.Abstractions
{
    public interface IPaymentConverter
    {
        Task<RecordPaymentRequest> ConvertToRequest(JsonElement data, CancellationToken cancellationToken);
    }
}
