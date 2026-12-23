namespace OrderFlow.Users.Application.CQRS;

public record LoginCommand(string UserName, string Password);

public record LoginResult(string UserName, DateTimeOffset LoginTime, IReadOnlyCollection<string> Roles);
