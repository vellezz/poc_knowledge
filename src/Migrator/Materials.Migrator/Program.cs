using Materials.Infrastructure.Persistence;
using Media.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Materials.Migrator: applies the pending EF Core migrations of every database of the repository, in a fixed order.
// Already applied migrations are skipped, so running it again is safe. The first failure logs the context and exits
// with code 1, so whatever waits for it (compose depends_on, a Kubernetes Job before the rollout) does not start.
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddDbContext<MaterialsDbContext>(options => MaterialsDbContext.Configure(options, Required(builder.Configuration, "Materials")));
builder.Services.AddDbContext<MediaDbContext>(options => MediaDbContext.Configure(options, Required(builder.Configuration, "Media")));

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Materials.Migrator");

Type[] contexts = [typeof(MaterialsDbContext), typeof(MediaDbContext)];
foreach (var contextType in contexts)
{
    await using var scope = host.Services.CreateAsyncScope();
    var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
    try
    {
        var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();
        logger.LogInformation("{Context}: {Count} migracji do zastosowania", contextType.Name, pending.Count);
        await context.Database.MigrateAsync();
    }
    catch (Exception exception)
    {
        logger.LogError(exception, "{Context}: migracja nie powiodła się", contextType.Name);
        return 1;
    }

    logger.LogInformation("{Context}: baza aktualna", contextType.Name);
}

return 0;

static string Required(IConfiguration configuration, string name)
    => configuration.GetConnectionString(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Brak ConnectionStrings:{name}.");
