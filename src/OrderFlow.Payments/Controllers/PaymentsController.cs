using Microsoft.AspNetCore.Mvc;
using OrderFlow.Contracts.Payments;
using OrderFlow.Payments.Application;

namespace OrderFlow.Payments.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController(
    RecordPaymentHandler handler,
    GetPaymentByOrderIdHandler getPayment,
    GetPaymentByIdHandler getPaymentById,
    UpdatePaymentHandler updatePayment) : ControllerBase
{
    [HttpGet("{paymentId:guid}")]
    public async Task<ActionResult<RecordPaymentResponse>> GetByPaymentId(
        Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await getPaymentById.HandleAsync(
            new GetPaymentByIdQuery(paymentId), cancellationToken);
        return Ok(payment);
    }

    [HttpGet("orders/{orderId:guid}")]
    public async Task<ActionResult<RecordPaymentResponse>> GetByOrderId(
        Guid orderId, CancellationToken cancellationToken)
    {
        var payment = await getPayment.HandleAsync(
            new GetPaymentByOrderIdQuery(orderId), cancellationToken);
        return Ok(payment);
    }

    [HttpPut("{paymentId:guid}")]
    public async Task<IActionResult> Update(
        Guid paymentId, [FromBody] UpdatePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await updatePayment.HandleAsync(
            new UpdatePaymentCommand(paymentId, request), cancellationToken);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<RecordPaymentResponse>> Create(
        [FromBody] RecordPaymentRequest request, CancellationToken cancellationToken)
    {

        var payment = await handler.HandleAsync(new RecordPaymentCommand(request), cancellationToken);
        return CreatedAtAction(nameof(GetByPaymentId), new { paymentId = payment.PaymentId }, payment);
    }
}
