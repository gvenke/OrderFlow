using OrderFlow.Products.Domain;

namespace OrderFlow.Products.Application
{
    public interface IProductsRepository
    {
        Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken);

        Task<Product?> GetByIdAsync(Guid ProductId, CancellationToken cancellationToken);

        Task<bool> ValidateList(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    }
}
