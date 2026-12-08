using OrderFlow.SharedContracts.Constants;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.SharedInfrastructure.Messaging;
using System.Text.Json;

namespace OrderFlow.Payments.Application
{
    public class PaymentHelper
    {

        public static async Task SendAuthorizationNotificationAsync(IPaymentAuthorizationConsumer consumer, IIntegrationEventPublisher publisher, JsonElement data, CancellationToken cancellationToken)
        {
            var result = await consumer.ConvertToResultAsync(data, cancellationToken);
            switch (result.Status)
            {
                case PaymentStatus.Authorized:
                    await publisher.PublishAsync(new PaymentAuthorized(
                        result.CorrelationId, result.ProviderPaymentId,
                        result.AuthorizedAmount, result.Currency, result.CaptureBefore), cancellationToken, commitChanges: true);
                    break;
                case PaymentStatus.Rejected:
                    await publisher.PublishAsync(new PaymentAuthorizationFailed(
                        result.CorrelationId, result.Reason ?? "Payment authorization was rejected."),
                        cancellationToken, commitChanges: true);
                    break;
                default:
                    throw new BusinessRuleException("Unsupported payment authorization status.");
            }

        }
     }

}
