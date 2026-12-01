using System.Data.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace Materials.Tests.Integration.Catalog;

/// <summary>Wspólne narzędzia deterministycznych testów wyścigów: kontekst z interceptorem i bramka na pierwszym UPDATE.</summary>
internal static class RaceHarness
{
    public static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Kontekst poza kontenerem DI aplikacji, z podanym interceptorem.</summary>
    public static CatalogDbContext NewDb(MaterialsAppFixture fixture, IInterceptor interceptor)
        => NewDb(fixture.Service<IConfiguration>().GetConnectionString("Materials")!, interceptor);

    /// <summary>Kontekst na podanej bazie (np. bazie innego hosta), z podanym interceptorem.</summary>
    public static CatalogDbContext NewDb(string connectionString, IInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDbContext.Configure(options, connectionString);
        options.AddInterceptors(interceptor);
        return new CatalogDbContext(options.Options);
    }
}

/// <summary>Wstrzymuje <paramref name="pauseAt"/>-te (domyślnie pierwsze) polecenie UPDATE do zwolnienia bramki.</summary>
internal sealed class PauseBeforeFirstUpdate(int pauseAt = 1) : DbCommandInterceptor
{
    private int _updates;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
            && Interlocked.Increment(ref _updates) == pauseAt)
        {
            Reached.SetResult();
            await Release.Task;
        }

        return result;
    }
}
