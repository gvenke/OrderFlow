namespace OrderFlow.SharedInfrastructure.Persistence;

public interface IUnitOfWork
{

    Task SaveChangesAsync(CancellationToken cancellationToken);
    
}