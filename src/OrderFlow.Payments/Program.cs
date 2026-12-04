using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments;
using OrderFlow.Payments.Abstractions;
using OrderFlow.Payments.Application;
using OrderFlow.Payments.Infrastructure;
using OrderFlow.Payments.Infrastructure.Persistence;
using OrderFlow.SharedInfrastructure.Configuration;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.SharedInfrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    builder.Configuration.InsertSharedUserSecrets();

var connectionString = builder.Configuration.GetConnectionString("Payments")
    ?? throw new InvalidOperationException("The Payments connection string is missing.");
var connection = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "Payments" };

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
builder.Services.AddDbContext<PaymentsDbContext>(options => options.UseSqlServer(connection.ConnectionString));
builder.Services.AddScoped<IUnitOfWork, PersistenceUnitOfWork<PaymentsDbContext>>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<RecordPaymentHandler>();
builder.Services.AddScoped<GetPaymentByOrderIdHandler>();
builder.Services.AddScoped<GetPaymentByIdHandler>();
builder.Services.AddScoped<UpdatePaymentHandler>();
builder.Services.AddPaymentsMessaging(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.MapControllers();

app.Run();