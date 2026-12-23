using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Health;
using OrderFlow.Inventory.Application;
using OrderFlow.Inventory.Application.CQRS;
using OrderFlow.Inventory.Infrastructure.Messaging;
using OrderFlow.Inventory.Infrastructure.Messaging.Consumers;
using OrderFlow.Inventory.Infrastructure.Persistence;
using OrderFlow.SharedInfrastructure.Configuration;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.SharedInfrastructure.Persistence;
using System.Data;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    builder.Configuration.InsertSharedUserSecrets();
builder.Services.AddOrderFlowExceptionHandling();
builder.Services.AddScoped<UpdateInventoryHandler>();

builder.Services.AddControllers();

builder.Services.AddHttpClient("Products", client =>
{
    var baseUrl = builder.Configuration["Products:BaseUrl"]
        ?? throw new InvalidOperationException("Products:BaseUrl is missing.");
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/", UriKind.Absolute);
});

// Give the health listener its own port when the launcher supplies no URL or port.
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])
    && string.IsNullOrWhiteSpace(builder.Configuration["http_ports"])
    && string.IsNullOrWhiteSpace(builder.Configuration["https_ports"]))
{
    builder.Configuration["urls"] = "http://127.0.0.1:5102";
}

var connectionString = builder.Configuration.GetConnectionString("Inventory")
    ?? throw new InvalidOperationException("ConnectionStrings:Inventory is missing.");

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? throw new InvalidOperationException("RabbitMq:Host is missing.");

var rabbitUsername = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException("RabbitMq:Username is missing.");

var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException("RabbitMq:Password is missing.");

builder.Services.AddDbContext<InventoryDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();

builder.Services.AddScoped<IUnitOfWork, PersistenceUnitOfWork<InventoryDbContext>>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<InventoryConsumer>();
    x.AddSagaStateMachine<InventoryStateMachine, InventoryState>()
        .EntityFrameworkRepository(repository =>
        {
            repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            repository.ExistingDbContext<InventoryDbContext>();
        });

    x.AddEntityFrameworkOutbox<InventoryDbContext>(options =>
    {
        // Resolve SQL lock table names from the EF model for the current schema.
        options.UseSqlServer(false);
        options.IsolationLevel = IsolationLevel.RepeatableRead;
        options.UseBusOutbox();
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitHost, builder.Configuration["RabbitMq:VirtualHost"] ?? "/", host =>
        {
            host.Username(rabbitUsername);
            host.Password(rabbitPassword);
        });

        cfg.ReceiveEndpoint("inventory", endpoint =>
        {
            endpoint.UseMessageRetry(retry =>
                retry.Intervals(100, 500, 1000, 2000));

            endpoint.UseEntityFrameworkOutbox<InventoryDbContext>(context);
            endpoint.ConfigureConsumer<InventoryConsumer>(context);
            endpoint.ConfigureSaga<InventoryState>(context);
        });
    });
});

// NEW: Wait for MassTransit startup.
builder.Services.Configure<MassTransitHostOptions>(
    options =>
    {
        options.WaitUntilStarted = true;
        options.StartTimeout = TimeSpan.FromSeconds(60);
    });

// NEW: Health checks
builder.Services.AddHealthChecks()
    .AddDbContextCheck<InventoryDbContext>(
        name: "inventory-database",
        tags: new[] { "ready" });


var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.MapControllers();
app.MapOrderFlowHealthChecks();

app.Run();
