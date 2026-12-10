using OrderFlow.Payments.Infrastructure.PaymentProviders;
using OrderFlow.Payments.Abstractions;
using OrderFlow.SharedContracts.Constants;
using MassTransit;
using OrderFlow.Payments.Infrastructure.Persistence;
using OrderFlow.SharedInfrastructure.Messaging;

namespace OrderFlow.Payments;

public static class StartupExtensions
{
    public static void AddPaymentsMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IIntegrationEventPublisher, MassTransitEventPublisher>();

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddKeyedScoped<IPaymentAuthorizationConsumer, MockPaymentAuthorizationConsumer>("mock");
        services.AddScoped<IPaymentAuthorizationConsumer>(scope =>
            scope.GetRequiredService<IHttpContextAccessor>().HttpContext?.Features.Get<IPaymentAuthorizationConsumer>()
            ?? throw new InvalidOperationException("A payment authorization provider has not been selected for this request."));

        services.AddMassTransit(bus =>
        {
            bus.AddConsumer<PaymentLifecycleConsumer>();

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

                rabbit.ReceiveEndpoint(Constants.Payments, endpoint =>
                {
                    endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 2000));
                    endpoint.UseEntityFrameworkOutbox<PaymentsDbContext>(context);
                    endpoint.ConfigureConsumer<PaymentLifecycleConsumer>(context);
                });
            });
        });
    }
}
