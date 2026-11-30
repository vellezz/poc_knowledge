using System.Data.Common;
using Materials.Catalog;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Wspólne narzędzia deterministycznych testów wyścigów: kontekst z interceptorem i bramka na pierwszym UPDATE.</summary>
internal static class RaceHarness
{
    public static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Kontekst poza kontenerem DI aplikacji, z podanym interceptorem.</summary>
    public static CatalogDbContext NewDb(MaterialsAppFixture fixture, IInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDbContext.Configure(options, fixture.Service<IConfiguration>().GetConnectionString("Materials")!);
        options.AddInterceptors(interceptor);
        return new CatalogDbContext(options.Options);
    }
}

/// <summary>Wstrzymuje pierwsze polecenie UPDATE do zwolnienia bramki.</summary>
internal sealed class PauseBeforeFirstUpdate : DbCommandInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
            && Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }

        return result;
    }
}
