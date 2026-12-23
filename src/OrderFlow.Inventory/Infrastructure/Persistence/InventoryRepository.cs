using Microsoft.EntityFrameworkCore;
using OrderFlow.Inventory.Application;
using OrderFlow.Inventory.Domain;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.Inventory.Infrastructure.Persistence
{
    public class InventoryRepository(InventoryDbContext context) : IInventoryRepository
    {
        
        public async Task UpdateInventory(IEnumerable<ValueTuple<Guid, int>> items, CancellationToken cancellationToken)
        {
            if (context.Database.CurrentTransaction == null) throw new BusinessRuleException("UpdateInventory must be executed in a transaction.");

            var stockItems = await context.StockItems
                .Where(x => items.Select(i => i.Item1).ToArray().Contains(x.ProductId)).ToDictionaryAsync(x => x.ProductId, cancellationToken); ;


            foreach(var item in items)
            {
                if (stockItems.TryGetValue(item.Item1, out var stock))
                    stock.AddStock(item.Item2);
                else
                    await context.StockItems.AddAsync(new StockItem(item.Item1, item.Item2), cancellationToken);
            }
        }
    }
}
