namespace OrderFlow.Application.CQRS;

public record UpdateOrderCommand(
    int Id,
    int Quantity);
