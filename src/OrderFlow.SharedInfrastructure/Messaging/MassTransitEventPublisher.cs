using MassTransit;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedInfrastructure.Persistence;

namespace OrderFlow.SharedInfrastructure.Messaging;

public class MassTransitEventPublisher(IPublishEndpoint publishEndpoint, IUnitOfWork unitOfWork)
    : IIntegrationEventPublisher
{
    public async Task PublishAsync<T>(T message, CancellationToken cancellationToken, bool commitChanges) where T : IEvent
    {
        await publishEndpoint.Publish(message, cancellationToken);
        if (commitChanges) await unitOfWork.SaveChangesAsync(cancellationToken);
    }

}