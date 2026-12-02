using OrderFlow.Contracts.Events;

namespace OrderFlow.Application.Abstractions
{
    public interface IIntegrationEventPublisher
    {
        Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T: IEvent;
    }


}