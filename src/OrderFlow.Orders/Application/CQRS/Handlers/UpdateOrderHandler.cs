using OrderFlow.SharedInfrastructure.Persistence;
using OrderFlow.Application.Abstractions;

namespace OrderFlow.Application.CQRS;

public class UpdateOrderHandler(IOrderRepository repository, IUnitOfWork unitOfWork)
{
    public async Task<bool> Handle(UpdateOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdForUpdateAsync(
            command.Id, cancellationToken);

        if (order is null)
            return false;

        order.UpdateQuantity(command.Quantity);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}