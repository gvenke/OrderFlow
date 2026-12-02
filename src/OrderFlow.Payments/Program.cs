using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Payments.Application;
using OrderFlow.Payments.Infrastructure.Persistence;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Payments")
    ?? throw new InvalidOperationException("The Payments connection string is missing.");
var connection = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "Payments" };

builder.Services.AddControllers();
builder.Services.AddOrderFlowExceptionHandling();
builder.Services.AddDbContext<PaymentsDbContext>(options => options.UseSqlServer(connection.ConnectionString));
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<RecordPaymentHandler>();
builder.Services.AddScoped<GetPaymentByOrderIdHandler>();
builder.Services.AddScoped<GetPaymentByIdHandler>();
builder.Services.AddScoped<UpdatePaymentHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.MapControllers();

app.Run();