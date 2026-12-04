using System.Text.Json;
using OrderFlow.Contracts.Constants;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Payments.Abstractions;

public interface IPaymentAuthorizationConsumer
{
    Task<PaymentAuthorizationResult> ConvertToResultAsync(JsonElement data, CancellationToken cancellationToken);
}

public record PaymentAuthorizationResult(Guid CorrelationId, string ProviderPaymentId, decimal AuthorizedAmount, string Currency, DateTimeOffset CaptureBefore, PaymentStatus Status, string? Reason = null);
