using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Materials.Tests.Integration.Catalog;

/// <summary>
/// Wspólne narzędzia deterministycznych testów wyścigów: limit czasu bramki i bramka na pierwszym UPDATE (strona zapisu
/// z interceptorem: <see cref="CatalogWriteSide"/>).
/// </summary>
internal static class RaceHarness
{
    public static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);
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
