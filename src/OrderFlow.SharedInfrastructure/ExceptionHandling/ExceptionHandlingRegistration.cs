using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace OrderFlow.SharedInfrastructure.ExceptionHandling;

public static class ExceptionHandlingRegistration
{
    public static IServiceCollection AddOrderFlowExceptionHandling(this IServiceCollection services)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
                context.ProblemDetails.Extensions.TryAdd(
                    "traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
        });
        return services;
    }
}
