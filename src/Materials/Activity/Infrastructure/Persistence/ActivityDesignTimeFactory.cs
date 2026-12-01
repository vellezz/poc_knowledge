using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Materials.Activity.Infrastructure.Persistence;

/// <summary>Pozwala narzędziom EF (<c>dotnet ef</c>) zbudować kontekst bez działającej bazy i bez konfiguracji hosta.</summary>
public sealed class ActivityDesignTimeFactory : IDesignTimeDbContextFactory<ActivityDbContext>
{
    public ActivityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ActivityDbContext>();
        ActivityDbContext.Configure(options, "Server=localhost;Database=materials-design-time;Trusted_Connection=True;TrustServerCertificate=True");
        return new ActivityDbContext(options.Options);
    }
}
