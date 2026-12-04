using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Health;
using OrderFlow.Contracts.Constants;
using OrderFlow.Orchestrator.Persistence;
using OrderFlow.Orchestrator.Sagas;

using OrderFlow.SharedInfrastructure.Configuration;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    builder.Configuration.InsertSharedUserSecrets();

// Give the health listener its own port when the launcher supplies no URL or port.
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])
    && string.IsNullOrWhiteSpace(builder.Configuration["http_ports"])
    && string.IsNullOrWhiteSpace(builder.Configuration["https_ports"]))
{
    builder.Configuration["urls"] = "http://127.0.0.1:5101";
}

// -----------------------------------------------------
// Configuration
// -----------------------------------------------------

var connectionString = builder.Configuration
    .GetConnectionString("OrderFlow")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:OrderFlow is missing.");

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? "localhost";

var rabbitUsername = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException(
        "RabbitMq:Username is missing.");

var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException(
        "RabbitMq:Password is missing.");

// -----------------------------------------------------
// EF Core - Saga Persistence
// -----------------------------------------------------

builder.Services.AddDbContext<OrderSagaDbContext>(options =>
{
    options.UseSqlServer(connectionString, sql =>
    {
        // Separate migration history from Orders API
        sql.MigrationsHistoryTable(
            "__OrderSagaMigrationsHistory");
    });
});

// -----------------------------------------------------
// MassTransit
// -----------------------------------------------------

builder.Services.AddMassTransit(x =>
{
    // Register our Order state machine
    x.AddSagaStateMachine<
        OrderStateMachine,
        OrderState,
        OrderStateDefinition>()
        .EntityFrameworkRepository(r =>
        {
            // SQL Server pessimistic concurrency
            r.ConcurrencyMode =
                ConcurrencyMode.Pessimistic;

            // Use our registered DbContext
            r.ExistingDbContext<OrderSagaDbContext>();
        });

    x.AddSagaStateMachine<PaymentStateMachine, PaymentState>()
        .EntityFrameworkRepository(repository =>
        {
            repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            repository.ExistingDbContext<OrderSagaDbContext>();
        });

    // Consumer Outbox for reliable message processing
    x.AddEntityFrameworkOutbox<OrderSagaDbContext>(o =>
    {
        // Resolve SQL lock table names from the EF model for the current schema.
        o.UseSqlServer(false);
    });

    // RabbitMQ transport
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitHost, builder.Configuration["RabbitMq:VirtualHost"] ?? "/", h =>
        {
            h.Username(rabbitUsername);
            h.Password(rabbitPassword);
        });

        cfg.ReceiveEndpoint(Constants.Saga, endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 2000));
            endpoint.UseEntityFrameworkOutbox<OrderSagaDbContext>(context);
            endpoint.ConfigureSaga<PaymentState>(context);
        });

        // Creates the remaining receive endpoints
        cfg.ConfigureEndpoints(context);
    });
});

// NEW: Wait for the MassTransit bus to start.
builder.Services.Configure<MassTransitHostOptions>(
    options =>
    {
        options.WaitUntilStarted = true;
        options.StartTimeout = TimeSpan.FromSeconds(60);
    });

builder.Services.AddHostedService<InventoryDeadlineWorker>();

// NEW: Health checks
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrderSagaDbContext>(
        name: "saga-database",
        tags: new[] { "ready" });

// -----------------------------------------------------
// Start application
// -----------------------------------------------------

var app = builder.Build();

var logger = app.Services
    .GetRequiredService<ILogger<Program>>();

var lifetime = app.Services
    .GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStarted.Register(() =>
{
    logger.LogInformation(
        "OrderFlow Orchestrator has started successfully.");
});

lifetime.ApplicationStopping.Register(() =>
{
    logger.LogInformation(
        "OrderFlow Orchestrator is shutting down.");
});

// The Orchestrator doesn't need controllers.
app.MapOrderFlowHealthChecks();

app.Run();