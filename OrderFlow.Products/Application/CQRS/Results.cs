namespace OrderFlow.Products.Application.CQRS.Results
{
    public record GetProductResult(
        Guid ProductId,
        string Name,
        decimal UnitPrice);
}
