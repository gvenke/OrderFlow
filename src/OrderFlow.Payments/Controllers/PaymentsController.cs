using OrderFlow.SharedInfrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.SharedContracts.Constants;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Payments.Abstractions;
using OrderFlow.Payments.Application;
using System.Text.Json;

namespace OrderFlow.Payments.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentsController(
    RecordPaymentHandler handler,
    GetPaymentByIdHandler getPaymentById,
    UpdatePaymentHandler updatePayment) : ControllerBase
{
    [HttpGet("{paymentId:guid}")]
    public async Task<ActionResult<RecordPaymentResponse>> GetByPaymentId(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await getPaymentById.HandleAsync(
            new GetPaymentByIdQuery(paymentId), cancellationToken);

        return Ok(payment);
    }

    [HttpPut("{paymentId:guid}")]
    public async Task<IActionResult> Update(Guid paymentId, [FromBody] UpdatePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await updatePayment.HandleAsync(
            new UpdatePaymentCommand(paymentId, request), cancellationToken);

        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<RecordPaymentResponse>> Create([FromBody] RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await handler.HandleAsync(new RecordPaymentCommand(request), cancellationToken);
        return CreatedAtAction(nameof(GetByPaymentId), new { paymentId = payment.PaymentId }, payment);
    }

    [HttpPost("authorize/{provider}")]
    public async Task<IActionResult> Authorize(string provider, [FromBody] JsonElement request, CancellationToken cancellationToken, [FromServices] IPaymentAuthorizationConsumer consumer, [FromServices] IIntegrationEventPublisher publisher, [FromServices] IConfiguration configuration)
    {
        //if (!string.Equals(provider, "mock", StringComparison.OrdinalIgnoreCase) ||
        //    !configuration.GetValue<bool>("Payments:EnableMockProvider"))
        //{
        //    return NotFound();
        //}

        await PaymentHelper.SendAuthorizationNotificationAsync(consumer, publisher, request, cancellationToken);
        return Accepted();
    }
}