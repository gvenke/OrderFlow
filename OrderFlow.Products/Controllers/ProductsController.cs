using MassTransit.Initializers;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.Products.Application.CQRS;
using OrderFlow.Products.Application.CQRS.Results;
using OrderFlow.SharedContracts.Responses;

namespace OrderFlow.Products.Controllers
{
    [ApiController]
    [Route("api/v1/products")]
    public class ProductsController() : ControllerBase
    {

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<GetProductResponse>>> GetAll(GetAllProductsHandler handler, CancellationToken cancellationToken)
        {
            var results = await handler.Handle(cancellationToken);
            return Ok(results.Select(x => new GetProductResponse(x.ProductId, x.Name, x.UnitPrice)).ToList());
        }

        [HttpGet("{productId:Guid}")]
        public async Task<ActionResult<GetProductResponse>> GetById(Guid productId, GetProductByIdHandler handler, CancellationToken cancellationToken)
        {
            var result = await handler.Handle(productId, cancellationToken);
            return Ok(new GetProductResponse(result.ProductId, result.Name, result.UnitPrice));
        }

        [HttpPut("validate")]
        public async Task<IActionResult> ValidateProducts([FromBody] IReadOnlyCollection<Guid> productIds, ValidateProductsHandler handler, CancellationToken cancellationToken)
        {
            return await handler.Handle(productIds, cancellationToken) ? NoContent() : BadRequest();
        }
    }
}
