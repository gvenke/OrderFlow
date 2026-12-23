using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Inventory.Application.CQRS;
using OrderFlow.Inventory.Domain;
using OrderFlow.Inventory.Infrastructure.Persistence;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedContracts.Requests;
using System.Collections.Immutable;
using System.Data;
using System.Net;
using System.Net.Http.Json;

namespace OrderFlow.Inventory.Presentation.Controllers;

[ApiController]
[Route("api/v1/inventory")]
public class InventoryController(UpdateInventoryHandler handler) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> UpdateInventory([FromBody] IReadOnlyCollection<UpdateInventoryRequest> requests, CancellationToken cancellationToken)
    {
        var items = requests.Select(x => new UpdateInventoryCommand(x.ProductId, x.Quantity)).ToImmutableArray();
        await handler.Handle(items, cancellationToken);
        return NoContent();
    }
}
