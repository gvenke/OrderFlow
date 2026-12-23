using OrderFlow.Products.Application.CQRS.Results;

namespace OrderFlow.Products.Application.CQRS;

public class GetAllProductsHandler(IProductsRepository repository)
{

    public async Task<IEnumerable<GetProductResult>> Handle(CancellationToken cancellationToken)
    {
        var results = await repository.GetAllAsync(cancellationToken);
        return results.Select(x => new GetProductResult(x.ProductId, x.Item, x.UnitPrice));
    }

}

public class GetProductByIdHandler(IProductsRepository repository)
{
    public async Task<GetProductResult> Handle(Guid productId, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(productId, cancellationToken);
        return new GetProductResult(result.ProductId, result.Item, result.UnitPrice);
    }
}

public class ValidateProductsHandler(IProductsRepository repository)
{
    public async Task<bool> Handle(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        return await repository.ValidateList(productIds, cancellationToken);
    }
}
