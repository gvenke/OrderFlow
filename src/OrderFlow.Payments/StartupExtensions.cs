using MassTransit;
using OrderFlow.Payments.Infrastructure.Persistence;
using OrderFlow.SharedInfrastructure.Messaging;

namespace OrderFlow.Payments;

public static class StartupExtensions
{
    public static void AddPaymentsMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IIntegrationEventPublisher, MassTransitEventPublisher>();

        services.AddMassTransit(bus =>
        {
            bus.AddEntityFrameworkOutbox<PaymentsDbContext>(outbox =>
            {
                outbox.UseSqlServer(false);
                outbox.UseBusOutbox();
            });

            bus.UsingRabbitMq((context, rabbit) =>
            {
                var host = configuration["RabbitMq:Host"] ?? "localhost";
                var username = configuration["RabbitMq:Username"]
                    ?? throw new InvalidOperationException("RabbitMq:Username is missing.");
                var password = configuration["RabbitMq:Password"]
                    ?? throw new InvalidOperationException("RabbitMq:Password is missing.");

                rabbit.Host(host, configuration["RabbitMq:VirtualHost"] ?? "/", connection =>
                {
                    connection.Username(username);
                    connection.Password(password);
                });
            });
        });
    }
}