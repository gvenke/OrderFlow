using OrderFlow.SharedContracts.Constants;
using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Infrastructure.PaymentProviders;

public class MockPaymentAuthorizationConsumer : PaymentAuthorizationConsumerBase<MockPaymentDto>
{
    protected override Task<PaymentAuthorizationResult> ConvertToResult(MockPaymentDto data, CancellationToken cancellationToken)
    {
        if (data.CorrelationId == Guid.Empty)
            throw new DomainValidationException("The order correlation ID is required.");

        if (!data.Authorized)
        {
            if (string.IsNullOrWhiteSpace(data.Reason) || data.Reason.Length > 500)
                throw new DomainValidationException("A rejection reason of up to 500 characters is required.");

            return Task.FromResult(new PaymentAuthorizationResult(
                data.CorrelationId, string.Empty, 0, string.Empty, default, PaymentStatus.Rejected, data.Reason));
        }

        if (string.IsNullOrWhiteSpace(data.ProviderPaymentId) || data.ProviderPaymentId.Length > 255 ||
            data.Amount <= 0 || data.Amount > 9_999_999_999_999_999.99m || decimal.Round(data.Amount, 2) != data.Amount ||
            data.Currency is not { Length: 3 } currency || !currency.All(char.IsAsciiLetter) ||
            data.CaptureBefore is null)
        {
            throw new DomainValidationException("Provider payment ID, amount, currency, and capture deadline are required.");
        }

        return Task.FromResult(new PaymentAuthorizationResult(
            data.CorrelationId, data.ProviderPaymentId, data.Amount, currency,
            data.CaptureBefore.Value, PaymentStatus.Authorized));
    }
}

public record MockPaymentDto(Guid CorrelationId, bool Authorized, string? ProviderPaymentId, decimal Amount, string? Currency, DateTimeOffset? CaptureBefore, string? Reason);
