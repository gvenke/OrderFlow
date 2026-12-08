using OrderFlow.SharedContracts.Events;

namespace OrderFlow.SharedInfrastructure.Messaging
{
    public interface IIntegrationEventPublisher
    {
        Task PublishAsync<T>(T message, CancellationToken cancellationToken, bool commitChanges) where T : IEvent;
    }


}