using MassTransit;
using OrderFlow.Infrastructure.Persistence;

namespace OrderFlow.Infrastructure.Messaging.Consumers;

public class OrderStatusConsumerDefinition
    : ConsumerDefinition<OrderStatusConsumer>
{
    public OrderStatusConsumerDefinition()
    {
        Endpoint(e =>
        {
            e.Name = "order-status";
            e.ConcurrentMessageLimit = 1;
        });
    }

    protected override void ConfigureConsumer(IReceiveEndpointConfigurator endpointConfigurator, IConsumerConfigurator<OrderStatusConsumer> consumerConfigurator, IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r =>
            r.Intervals(100, 500, 1000));

        endpointConfigurator
            .UseEntityFrameworkOutbox<OrderFlowDbContext>(
                context);
    }
}