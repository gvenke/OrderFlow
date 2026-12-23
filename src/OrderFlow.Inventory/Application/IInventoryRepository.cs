using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.Inventory.Application
{
    public interface IInventoryRepository
    {
        public Task UpdateInventory(IEnumerable<ValueTuple<Guid, int>> items, CancellationToken cancellationToken);

    }
}
