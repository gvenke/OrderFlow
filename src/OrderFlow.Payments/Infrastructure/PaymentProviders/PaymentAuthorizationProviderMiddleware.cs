using Microsoft.AspNetCore.Mvc.Controllers;
using OrderFlow.Payments.Abstractions;
using OrderFlow.Payments.Controllers;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Infrastructure.PaymentProviders;

public class PaymentAuthorizationProviderMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action?.MethodInfo.DeclaringType == typeof(PaymentsController) &&
            action.MethodInfo.Name == nameof(PaymentsController.Authorize))
        {
            var provider = context.Request.RouteValues["provider"]?.ToString()?.ToLowerInvariant();
            var consumer = provider is null ? null : context.RequestServices.GetKeyedService<IPaymentAuthorizationConsumer>(provider);
            if (consumer is null)
                throw new DomainValidationException("The payment authorization provider is unsupported.");

            context.Features.Set(consumer);
        }

        return next(context);
    }
}
