using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Payments;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OrderFlow.Infrastructure.PaymentProviders
{
    public abstract class PaymentConverterBase<T> : IPaymentConverter where T: class
    {
        protected T? _dto = default;

        // 1. Entry point that accepts raw JsonElement
        public async Task<RecordPaymentRequest> ConvertToRequest(JsonElement rawData, CancellationToken cancellationToken)
        {
            _dto = rawData.Deserialize<T>();
            if (_dto is null) throw new JsonException($"Failed to deserialize payload into {typeof(T).Name}.");            
            return await ConvertToRequest(_dto, cancellationToken);
        }


        protected abstract Task<RecordPaymentRequest> ConvertToRequest(T data, CancellationToken cancellationToken);
    }
}
