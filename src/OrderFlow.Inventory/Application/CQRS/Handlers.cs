using MassTransit;
using Microsoft.AspNetCore.Http;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedInfrastructure.ExceptionHandling;
using OrderFlow.SharedInfrastructure.Persistence;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace OrderFlow.Inventory.Application.CQRS
{
    public class UpdateInventoryHandler(IInventoryRepository repository, IPublishEndpoint publisher, IHttpClientFactory httpClients, IUnitOfWork unitOfWork)
    {
        public async Task Handle(IReadOnlyCollection<UpdateInventoryCommand> items, CancellationToken cancellationToken)
        {
            

            var productIds = items.Select(x => x.ProductId).Distinct().ToArray();

            if (productIds.Length != items.Count)
                throw new DomainValidationException("Each product may appear only once per request.");
            else if (productIds.Length == 0) 
                return; 
            
            using var products = httpClients.CreateClient("Products");
            using var validation = await products.PutAsJsonAsync("api/v1/products/validate", productIds, cancellationToken);

            if (validation.StatusCode == HttpStatusCode.BadRequest)
                throw new DomainValidationException("One or more product IDs do not exist in Products.");
            else if (validation.StatusCode != HttpStatusCode.NoContent)
                throw new DownstreamCallException("Could not validate the product IDs");

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
            await repository.UpdateInventory(items.Select(x => (x.ProductId, x.Quantity)), cancellationToken);

            foreach (var item in items)
            {
                await publisher.Publish(new InventoryStockUpdated(item.ProductId), cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);

        }
    }
}
