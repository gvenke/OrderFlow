using System.Text.Json;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Infrastructure.PaymentProviders;

public abstract class PaymentAuthorizationConsumerBase<T> : IPaymentAuthorizationConsumer where T : class
{
    public Task<PaymentAuthorizationResult> ConvertToResultAsync(JsonElement rawData, CancellationToken cancellationToken)
    {
        try
        {
            var data = rawData.Deserialize<T>(JsonSerializerOptions.Web)
                ?? throw new DomainValidationException($"Missing {typeof(T).Name} payload.");
            return ConvertToResult(data, cancellationToken);
        }
        catch (JsonException)
        {
            throw new DomainValidationException($"Invalid {typeof(T).Name} payload.");
        }
    }

    protected abstract Task<PaymentAuthorizationResult> ConvertToResult(T data, CancellationToken cancellationToken);
}
