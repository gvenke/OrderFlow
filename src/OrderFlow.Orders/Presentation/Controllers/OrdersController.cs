using OrderFlow.Domain.Orders;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedInfrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Application.Services;
using OrderFlow.Application.CQRS;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;

namespace OrderFlow.Orders.Presentation.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrdersController(CreateOrderHandler createOrder, OrderService service, IIntegrationEventPublisher publisher) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CreateOrderResponse>> Create([FromBody] CreateOrderRequest request, CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty ||
            request.Quantity <= 0)
        {
            return BadRequest(
                "A valid product ID and positive quantity are required.");
        }

        var command = new CreateOrderCommand(
            request.ProductId,
            request.Quantity);

        var order = await createOrder.Handle(
            command,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = order.Id },
            new CreateOrderResponse(order.Id, order.Status.ToString()) { CorrelationId = order.CorrelationId });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<GetOrderResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var order = await service.GetByIdAsync(
            id, cancellationToken);

        return order is null
            ? NotFound()
            : Ok(order);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetOrderResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var orders = await service.GetAllAsync(
            cancellationToken);

        return Ok(orders);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        return await RequestAsync(id, correlationId => new OrderCancellationRequested(correlationId), cancellationToken);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateOrderRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return BadRequest("Quantity must be positive.");

        var order = await service.FindWorkflowAsync(id, cancellationToken);
        if (order is null)
            return NotFound();

        if (order.Value.Status != OrderStatus.Draft)
            return Conflict("Only draft orders can be updated.");

        await publisher.PublishAsync(new OrderQuantityUpdateRequested(order.Value.CorrelationId, request.Quantity),
            cancellationToken, commitChanges: true);
        return Accepted();
    }

    [HttpPost("{id:int}/shipping/approve")]
    public Task<IActionResult> ApproveShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingApprovalRequested(correlationId), cancellationToken);
    }

    [HttpPost("{id:int}/shipping/complete")]
    public Task<IActionResult> CompleteShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingSucceeded(correlationId), cancellationToken);
    }

    [HttpPost("{id:int}/shipping/fail")]
    public Task<IActionResult> FailShipping(int id, CancellationToken cancellationToken)
    {
        return RequestAsync(id, correlationId => new ShippingFailed(correlationId), cancellationToken);
    }

    private async Task<IActionResult> RequestAsync<T>(int id, Func<Guid, T> message, CancellationToken cancellationToken) where T : class, IEvent
    {
        var order = await service.FindWorkflowAsync(id, cancellationToken);
        if (order is null)
            return NotFound();

        if (order.Value.Status is not (OrderStatus.Cancelled or OrderStatus.Completed or OrderStatus.Failed))
            await publisher.PublishAsync(message(order.Value.CorrelationId), cancellationToken, commitChanges: true);
        return Accepted();
    }
}
