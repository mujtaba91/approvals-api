using Approvals.Api.Features.Departments;
using Approvals.Api.Features.Users;
using Microsoft.AspNetCore.Identity;

namespace Approvals.Api.Data;

// Development only: creates one user per role so login can be tried.
public static class DevSeeder
{
    public static void Seed(AppDbContext db, IPasswordHasher<User> hasher, string? password)
    {
        if (string.IsNullOrEmpty(password) || db.Users.Any())
        {
            return;
        }

        var engineering = new Department { Name = "Engineering" };

        db.Users.AddRange(
            NewUser("Admin", "admin@approvals.local", Role.Admin, null),
            NewUser("Manager", "manager@approvals.local", Role.Manager, engineering),
            NewUser("Employee", "employee@approvals.local", Role.Employee, engineering));
        db.SaveChanges();

        User NewUser(string name, string email, Role role, Department? department)
        {
            var user = new User
            {
                Name = name,
                Email = email,
                PasswordHash = string.Empty,
                Role = role,
                Department = department,
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            return user;
        }
    }
}
