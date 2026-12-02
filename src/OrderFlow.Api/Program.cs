using OrderFlow.Application.Abstractions;
using OrderFlow.Infrastructure;

using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.Api.OrderUpdates;
using OrderFlow.Application.Orders;
using OrderFlow.Application.Orders.CreateOrder;
using OrderFlow.Application.Orders.UpdateOrder;
using OrderFlow.Health;
using OrderFlow.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddHttpClient<IPaymentsClient, PaymentsClient>((services, client) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var baseUrl = configuration["Payments:BaseUrl"]
        ?? throw new InvalidOperationException("The Payments base URL is missing.");
    var internalKey = configuration["Payments:InternalApiKey"]
        ?? throw new InvalidOperationException("The Payments internal API key is missing.");

    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/", UriKind.Absolute);
    client.DefaultRequestHeaders.Add("X-OrderFlow-Payments-Key", internalKey);
});

builder.Services.AddOrderFlowExceptionHandling();

builder.Services.AddOpenApi();
builder.Services.AddApplication();

builder.AddOrderUpdates();

var app = builder.Build();

// Exception handler should run early
app.UseExceptionHandler();

app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapControllers();
app.MapOrderUpdates();

// NEW: Health endpoints
app.MapOrderFlowHealthChecks();

app.Run();
