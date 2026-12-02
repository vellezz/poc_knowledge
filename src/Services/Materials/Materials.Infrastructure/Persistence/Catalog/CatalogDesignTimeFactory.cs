using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Materials.Infrastructure.Persistence.Catalog;

/// <summary>Pozwala narzędziom EF (<c>dotnet ef</c>) zbudować kontekst bez działającej bazy i bez konfiguracji hosta.</summary>
public sealed class CatalogDesignTimeFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDbContext.Configure(options, "Server=localhost;Database=materials-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        return new CatalogDbContext(options.Options);
    }
}
