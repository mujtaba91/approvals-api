using Microsoft.EntityFrameworkCore;

namespace Approvals.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // TODO(me): DbSet<User>, DbSet<Department>, DbSet<Request>, DbSet<AuditEntry>

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
