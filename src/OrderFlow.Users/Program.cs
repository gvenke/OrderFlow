using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Health;
using OrderFlow.SharedInfrastructure.Configuration;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.Users.Application;
using OrderFlow.Users.Application.CQRS;
using OrderFlow.Users.Domain;
using OrderFlow.Users.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
    builder.Configuration.InsertSharedUserSecrets();

var connectionString = builder.Configuration.GetConnectionString("Users")
    ?? throw new InvalidOperationException("ConnectionStrings:Users is missing.");

builder.Services.AddControllers();
builder.Services.AddOrderFlowExceptionHandling();
builder.Services.AddDbContext<UsersDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<LoginHandler>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<UsersDbContext>(name: "users-database", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.MapControllers();
app.MapOrderFlowHealthChecks();

app.Run();
