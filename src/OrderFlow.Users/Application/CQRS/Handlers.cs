using Microsoft.AspNetCore.Identity;
using OrderFlow.Users.Domain;

namespace OrderFlow.Users.Application.CQRS;

public class LoginHandler(IUserRepository repository, IPasswordHasher<User> passwordHasher, TimeProvider timeProvider)
{
    public async Task<LoginResult?> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await repository.FindByUserName(command.UserName, cancellationToken);
        if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, command.Password) == PasswordVerificationResult.Failed)
            return null;

        var roleNames = user.Roles.Select(role => role.RoleName).Order(StringComparer.Ordinal).ToArray();
        return new LoginResult(user.UserName, timeProvider.GetUtcNow(), roleNames);
    }
}
