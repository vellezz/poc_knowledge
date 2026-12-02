using Materials.Infrastructure.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>Pozwala narzędziom EF (<c>dotnet ef</c>) zbudować model zapisu bez działającej bazy i bez konfiguracji hosta.</summary>
public sealed class DesignTimeWriteDbContextFactory : IDesignTimeDbContextFactory<MaterialsWriteDbContext>
{
    public MaterialsWriteDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MaterialsWriteDbContext>();
        MaterialsWriteDbContext.Configure(options, "Server=localhost;Database=materials-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        // Narzędzia EF nie zapisują przez jednostkę pracy: dyspozytor bez handlerów.
        return new MaterialsWriteDbContext(options.Options, new DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
    }
}
