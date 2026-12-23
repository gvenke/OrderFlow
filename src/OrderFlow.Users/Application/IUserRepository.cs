using OrderFlow.Users.Domain;

namespace OrderFlow.Users.Application;

public interface IUserRepository
{
    Task<User?> FindByUserName(string userName, CancellationToken cancellationToken);
}
