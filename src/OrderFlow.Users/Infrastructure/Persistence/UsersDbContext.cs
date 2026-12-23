using Microsoft.EntityFrameworkCore;
using OrderFlow.Users.Domain;

namespace OrderFlow.Users.Infrastructure.Persistence;

public class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.ToTable("Users");
        users.HasKey(user => user.UserId);
        users.Property(user => user.UserName).HasMaxLength(20).IsUnicode(false);
        users.HasIndex(user => user.UserName).IsUnique();
        users.Property(user => user.PasswordHash).HasColumnName("PassWord").HasMaxLength(100).IsUnicode(false);

        var roles = modelBuilder.Entity<Role>();
        roles.ToTable("Roles");
        roles.HasKey(role => role.RoleId);
        roles.Property(role => role.RoleName).HasMaxLength(20).IsUnicode(false);

        users.HasMany(user => user.Roles).WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "UserRoles",
                join => join.HasOne<Role>().WithMany().HasForeignKey("RoleId"),
                join => join.HasOne<User>().WithMany().HasForeignKey("UserId"),
                join => join.HasKey("RoleId", "UserId"));
    }
}
