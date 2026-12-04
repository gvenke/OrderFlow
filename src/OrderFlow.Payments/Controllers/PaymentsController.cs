using OrderFlow.SharedInfrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Contracts.Constants;
using OrderFlow.Contracts.Events;
using OrderFlow.Contracts.Requests;
using OrderFlow.Contracts.Responses;
using OrderFlow.Payments.Abstractions;
using OrderFlow.Payments.Application;
using System.Text.Json;

namespace OrderFlow.Payments.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentsController(
    RecordPaymentHandler handler,
    GetPaymentByOrderIdHandler getPayment,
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

    //[HttpGet("orders/{orderId:guid}")]
    //public async Task<ActionResult<RecordPaymentResponse>> GetByOrderId(Guid orderId, CancellationToken cancellationToken)
    //{
    //    var payment = await getPayment.HandleAsync(
    //        new GetPaymentByOrderIdQuery(orderId), cancellationToken);
    //    return Ok(payment);
    //}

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
    public async Task<IActionResult> Authorize(string provider, [FromBody] JsonElement request, CancellationToken cancellationToken, [FromServices] IPaymentAuthorizationConsumer consumer, [FromServices] IIntegrationEventPublisher publisher)
    {
        var result = await consumer.ConvertToResultAsync(request, cancellationToken);
        switch (result.Status)
        {
            case PaymentStatus.Authorized:
                await publisher.PublishAsync(new PaymentAuthorized(
                    result.CorrelationId, result.ProviderPaymentId,
                    result.AuthorizedAmount, result.Currency, result.CaptureBefore), cancellationToken, commitChanges: true);
                break;
            case PaymentStatus.Rejected:
                await publisher.PublishAsync(new PaymentAuthorizationFailed(
                    result.CorrelationId, result.Reason ?? "Payment authorization was rejected."),
                    cancellationToken, commitChanges: true);
                break;
            default:
                throw new InvalidOperationException("Unsupported payment authorization status.");
        }

        return NoContent();
    }
}