using Microsoft.EntityFrameworkCore;
using OrderFlow.Users.Application;
using OrderFlow.Users.Domain;

namespace OrderFlow.Users.Infrastructure.Persistence;

public class UserRepository(UsersDbContext dbContext) : IUserRepository
{
    public Task<User?> FindByUserName(string userName, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking().Include(user => user.Roles)
            .FirstOrDefaultAsync(user => user.UserName == userName, cancellationToken);
}
