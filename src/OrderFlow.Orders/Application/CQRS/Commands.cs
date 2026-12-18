namespace OrderFlow.Application.CQRS;

    public record CreateOrderCommand(
        Guid ProductId,
        int Quantity,
        decimal Amount);

