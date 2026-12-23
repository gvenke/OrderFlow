using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.Inventory.Application.CQRS
{
    public record UpdateInventoryCommand(Guid ProductId, int Quantity);
}
