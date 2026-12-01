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
        var orderUpdatesEnabled = development || production;

        if (orderUpdatesEnabled)
        {
            builder.Services.AddAuthentication();
            var signalR = builder.Services.AddSignalR();
            if (production)
                signalR.AddAzureSignalR();

            builder.Services.AddSingleton<IOrderNotifications, SignalROrderNotifications>();
        }

        builder.Services.AddInfrastructure(builder.Configuration, bus =>
        {
            if (orderUpdatesEnabled)
                bus.AddConsumer<OrderStatusChangedConsumer>();
        });
    }

    public static void MapOrderUpdates(this WebApplication app)
    {
        if (app.Environment.IsDevelopment() || app.Environment.IsProduction())
        {
            app.MapHub<OrdersHub>("/hubs/orders");
        }
    }
}
