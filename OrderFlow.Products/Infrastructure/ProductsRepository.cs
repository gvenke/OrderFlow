using Microsoft.EntityFrameworkCore;
using OrderFlow.Products.Application;
using OrderFlow.Products.Domain;

namespace OrderFlow.Products.Infrastructure
{
    public class ProductsRepository(ProductsDbContext db) : IProductsRepository 
    {
        public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await db.Products.AsNoTracking().OrderBy(x => x.Item).ToListAsync(cancellationToken);
        }

        public async Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
        {
            return await  db.Products.AsNoTracking().FirstAsync(x => x.ProductId == productId, cancellationToken) ?? throw new KeyNotFoundException($"");
        }
    }
}
