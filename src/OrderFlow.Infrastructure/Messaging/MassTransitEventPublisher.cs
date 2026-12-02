
using MassTransit;
using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Persistence.Messaging;

public class MassTransitEventPublisher(IPublishEndpoint publishEndpoint)
    : IIntegrationEventPublisher
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : IEvent
    {
        return publishEndpoint.Publish(message, cancellationToken);
    }

}
