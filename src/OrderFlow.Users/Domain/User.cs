namespace OrderFlow.Users.Domain;

public class User
{
    public Guid UserId { get; set; }
    public required string UserName { get; set; }
    public required string PasswordHash { get; set; }
    public ICollection<Role> Roles { get; } = new List<Role>();
}
