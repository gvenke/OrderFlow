using OrderFlow.Domain.Orders;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedInfrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Application.CQRS;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Orders.Application.CQRS.Handlers;

namespace OrderFlow.Orders.Presentation.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrdersController(GetOrderWorkflowStateHandler handler, IIntegrationEventPublisher publisher) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CreateOrderResponse>> Create(CreateOrderHandler handler, [FromBody] CreateOrderRequest request, CancellationToken cancellationToken)
    {

        var command = new CreateOrderCommand(
            request.ProductId,
            request.Quantity,
            request.Amount);

        var order = await handler.Handle(
            command,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = order.Id },
            new CreateOrderResponse(order.Id, order.Status.ToString()) { CorrelationId = order.CorrelationId });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<GetOrderResponse>> GetById(GetOrderByIdHandler handler, int id, CancellationToken cancellationToken)
    {
        //var order = await service.GetByIdAsync( id, cancellationToken);
        var result = await handler.Handle(id, cancellationToken);
        return Ok(new GetOrderResponse(result.Id, result.Status.ToString(), result.ProductId, result.Quantity));

    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetOrderResponse>>> GetAll(GetAllOrdersHandler handler, CancellationToken cancellationToken)
    {
        var orders = await handler.Handle(cancellationToken);
        return Ok(orders.Select(x => new GetOrderResponse(x.Id, x.Status.ToString(), x.ProductId, x.Quantity)));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        return await RequestAsync(id, correlationId => new OrderCancellationRequested(correlationId), cancellationToken);
    }

    /*
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateOrderRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return BadRequest("Quantity must be positive.");

        var order = await service.FindWorkflowAsync(id, cancellationToken);
        if (order is null)
            return NotFound();

        await publisher.PublishAsync(new OrderQuantityUpdateRequested(order.Value.CorrelationId, request.Quantity),
            cancellationToken, commitChanges: true);
        return Accepted();
    }
    */

    [HttpPut("{id:int}/shipping/approve")]
    public Task<IActionResult> ApproveShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingApprovalRequested(correlationId), cancellationToken);
    }

    [HttpPut("{id:int}/shipping/complete")]
    public Task<IActionResult> CompleteShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingSucceeded(correlationId), cancellationToken);
    }

    [HttpPut("{id:int}/shipping/fail")]
    public Task<IActionResult> FailShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingFailed(correlationId), cancellationToken);
    }

    private async Task<IActionResult> RequestAsync<T>(int id, Func<Guid, T> message, CancellationToken cancellationToken) where T : IEvent
    {
        var result = await handler.Handle(id, cancellationToken);

        if (result.Status is not (OrderStatus.Cancelled or OrderStatus.Completed or OrderStatus.Failed))
            await publisher.PublishAsync(message(result.CorrelationId), cancellationToken, true);
 
        return Accepted();
    }
}
