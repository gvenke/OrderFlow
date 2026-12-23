using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Health;
using OrderFlow.Products.Application;
using OrderFlow.Products.Application.CQRS;
using OrderFlow.Products.Infrastructure;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.SharedInfrastructure.Persistence;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Products")
    ?? throw new InvalidOperationException("The Products connection string is missing.");

builder.Services.AddDbContext<ProductsDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IUnitOfWork, PersistenceUnitOfWork<ProductsDbContext>>();
builder.Services.AddScoped<IProductsRepository, ProductsRepository>();
builder.Services.AddScoped<GetAllProductsHandler>();
builder.Services.AddScoped<GetProductByIdHandler>();
builder.Services.AddScoped<ValidateProductsHandler>();



// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddOrderFlowExceptionHandling();

//  Health checks
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ProductsDbContext>(
        name: "products-database",
        tags: new[] { "ready" });



var app = builder.Build();



// Configure the HTTP request pipeline.

//app.UseHttpsRedirection();

//app.UseAuthorization();
app.UseExceptionHandler();
app.UseStatusCodePages();
//app.UseRouting();
app.UseHttpsRedirection();
app.MapControllers();

// Liveness
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

// Readiness
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// All health checks
app.MapHealthChecks("/health");

app.Run();
