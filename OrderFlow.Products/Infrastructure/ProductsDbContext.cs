using Microsoft.EntityFrameworkCore;
using OrderFlow.Products.Domain;

namespace OrderFlow.Products.Infrastructure
{
   public class ProductsDbContext(DbContextOptions<ProductsDbContext> options) : DbContext(options)
    {
        public DbSet<Product> Products => Set<Product>();

    }
}
