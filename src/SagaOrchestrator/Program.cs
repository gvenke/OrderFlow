using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Health;
using OrderFlow.SharedContracts.Constants;
using SagaOrchestrator.Persistence;
using SagaOrchestrator.Sagas;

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
    .GetConnectionString("SagaOrchestrator")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:SagaOrchestrator is missing.");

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

builder.Services.AddDbContext<SagaOrchestratorDbContext>(options =>
{
    options.UseSqlServer(connectionString, sql =>
    {
        sql.MigrationsHistoryTable(
            "__SagaOrchestratorMigrationsHistory");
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
            r.ExistingDbContext<SagaOrchestratorDbContext>();
        });

    x.AddSagaStateMachine<PaymentStateMachine, PaymentState>()
        .EntityFrameworkRepository(repository =>
        {
            repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            repository.ExistingDbContext<SagaOrchestratorDbContext>();
        });

    // Consumer Outbox for reliable message processing
    x.AddEntityFrameworkOutbox<SagaOrchestratorDbContext>(o =>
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
            endpoint.UseEntityFrameworkOutbox<SagaOrchestratorDbContext>(context);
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
    .AddDbContextCheck<SagaOrchestratorDbContext>(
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