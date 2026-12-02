using Materials.Infrastructure.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MaterialsDbContext>
{
    public MaterialsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MaterialsDbContext>();
        MaterialsDbContext.Configure(options, "Server=localhost;Database=materials-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        return new MaterialsDbContext(options.Options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
