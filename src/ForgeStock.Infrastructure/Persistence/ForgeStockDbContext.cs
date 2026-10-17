
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence;

public sealed class ForgeStockDbContext(
    DbContextOptions<ForgeStockDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("inventory");

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ForgeStockDbContext).Assembly);
    }
}
