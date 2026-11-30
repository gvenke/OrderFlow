using MassTransit;
using OrderFlow.Application.Abstractions;
using OrderFlow.Infrastructure.Consumers;
using OrderFlow.Infrastructure.OrderUpdates;
using OrderFlow.Persistence;

namespace OrderFlow.Api.OrderUpdates;

internal static class OrderUpdatesEndpoints
{
    public static void AddOrderUpdates(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        var production = builder.Environment.IsProduction();

        if (development)
        {
            builder.Services.AddSingleton<OrderEventStreams>();
            builder.Services.AddSingleton<IOrderNotifications>(
                services => services.GetRequiredService<OrderEventStreams>());
        }
        else if (production)
        {
            builder.Services.AddAuthentication();
            builder.Services.AddSignalR();
            builder.Services.AddSingleton<IOrderNotifications, SignalROrderNotifications>();
        }

        builder.Services.AddInfrastructure(builder.Configuration, bus =>
        {
            if (development || production)
                bus.AddConsumer<OrderStatusChangedConsumer>();
        });
    }

    public static void MapOrderUpdates(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapGet("/api/v1/orders/{orderId:int}/events",
                (int orderId, OrderEventStreams streams, CancellationToken cancellationToken) =>
                    TypedResults.ServerSentEvents(
                        streams.SubscribeAsync(orderId, cancellationToken),
                        eventType: "OrderChanged"));
        }
        else if (app.Environment.IsProduction())
        {
            app.MapHub<OrdersHub>("/hubs/orders");
        }
    }
}
