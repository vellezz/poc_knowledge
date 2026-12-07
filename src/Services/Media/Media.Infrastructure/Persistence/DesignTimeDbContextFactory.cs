using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Media.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MediaDbContext>
{
    public MediaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MediaDbContext>();
        MediaDbContext.Configure(options, "Server=localhost;Database=media-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        return new MediaDbContext(options.Options);
    }
}
