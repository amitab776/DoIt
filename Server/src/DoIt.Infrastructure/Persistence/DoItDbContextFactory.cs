using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DoIt.Infrastructure.Persistence;

public sealed class DoItDbContextFactory : IDesignTimeDbContextFactory<DoItDbContext>
{
    public DoItDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DoItDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=doit_dev;Username=postgres;Password=postgres");
        return new DoItDbContext(optionsBuilder.Options);
    }
}
