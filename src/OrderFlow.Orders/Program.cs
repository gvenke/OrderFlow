using OrderFlow.Orders;

using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.Health;

using OrderFlow.SharedInfrastructure.Configuration;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    builder.Configuration.InsertSharedUserSecrets();

builder.Services.AddControllers();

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