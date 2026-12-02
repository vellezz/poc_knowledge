using Materials.Infrastructure.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Persistence.Write;

public sealed class DesignTimeWriteDbContextFactory : IDesignTimeDbContextFactory<MaterialsWriteDbContext>
{
    public MaterialsWriteDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MaterialsWriteDbContext>();
        MaterialsWriteDbContext.Configure(options, "Server=localhost;Database=materials-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        return new MaterialsWriteDbContext(options.Options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
