
using OrderFlow.Application.Abstractions;

namespace OrderFlow.Infrastructure.Persistence;

public class PersistenceUnitOfWork(OrderFlowDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
    }
}
