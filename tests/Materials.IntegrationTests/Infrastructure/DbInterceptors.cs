using System.Data.Common;
using System.Reflection;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests.Infrastructure;

internal static class DbInterception
{
    /// <summary>Osobny host aplikacji, którego konteksty EF (zapisu i odczytu) mają dodatkowy interceptor.</summary>
    public static WebApplicationFactory<Program> WithDbInterceptor(this MaterialsAppFixture fixture, IInterceptor interceptor)
        => fixture.WithServices(services => AddInterceptor(services, interceptor));

    /// <summary>Jak wyżej, ale na bazie podanego hosta (np. <see cref="MaterialsAppFixture.WithConnectionString"/>).</summary>
    public static WebApplicationFactory<Program> WithDbInterceptor(this WebApplicationFactory<Program> host, IInterceptor interceptor)
        => host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => AddInterceptor(services, interceptor)));

    private static void AddInterceptor(IServiceCollection services, IInterceptor interceptor)
    {
        services.ConfigureDbContext<MaterialsWriteDbContext>(options => options.AddInterceptors(interceptor));
        services.ConfigureDbContext<MaterialsReadDbContext>(options => options.AddInterceptors(interceptor));
    }
}

/// <summary>Polecenia SQL na tabelach biblioteki użytkownika — żeby liczyć osobno odczyty biblioteki i katalogu jednego żądania.</summary>
internal static class LibraryTables
{
    private static readonly string[] Names =
    [
        "[favor_favorite]", "[ucsta_user_content_state]", "[ucpos_user_content_position]", "[enrol_enrollment]",
        "[blkst_block_state]", "[crate_content_rating]", "[pcevt_processed_client_event]", "[uqcom_user_quiz_completion]", "[lrner_learner]",
    ];

    public static bool Touches(string sql) => Names.Any(name => sql.Contains(name, StringComparison.Ordinal));
}

/// <summary>
/// Liczy polecenia SQL wykonane przez konteksty EF hosta (szukanie zapytań per pozycja, N+1); z <paramref name="matches"/>
/// tylko polecenia, których tekst spełnia warunek.
/// </summary>
internal sealed class CommandCounter(Func<string, bool>? matches = null) : DbCommandInterceptor
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Reset() => Interlocked.Exchange(ref _count, 0);

    private void Record(DbCommand command)
    {
        if (matches is null || matches(command.CommandText))
            Interlocked.Increment(ref _count);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Record(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Wykonuje akcję w osobnym hoście z licznikiem (klient czytelnika mental/pl): raz na rozgrzewkę, raz liczoną.
    /// Zwraca wynik drugiego wykonania i liczbę jego poleceń.
    /// </summary>
    public static async Task<(T Result, int Commands)> CountAsync<T>(MaterialsAppFixture fixture, Func<HttpClient, Task<T>> action)
    {
        var counter = new CommandCounter();
        await using var factory = fixture.WithDbInterceptor(counter);
        using var client = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory);

        await action(client);
        counter.Reset();
        var result = await action(client);
        return (result, counter.Count);
    }
}

/// <summary>Po uzbrojeniu rzuca wyjątek z fabryki przy każdym kolejnym poleceniu SQL hosta (szew testowy dla obsługi błędów).</summary>
/// <remarks>Z <paramref name="matches"/> rzuca tylko dla poleceń, których tekst spełnia warunek.</remarks>
internal sealed class FailingCommands(Func<Exception> exception, Func<string, bool>? matches = null) : DbCommandInterceptor
{
    private volatile bool _armed;

    private bool Fails(DbCommand command) => _armed && (matches is null || matches(command.CommandText));

    public void Arm() => _armed = true;

    public void Disarm() => _armed = false;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        => Fails(command) ? throw exception() : ValueTask.FromResult(result);

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        => Fails(command) ? throw exception() : ValueTask.FromResult(result);

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => Fails(command) ? throw exception() : ValueTask.FromResult(result);
}

/// <summary>
/// <see cref="SqlException"/> z zadanym numerem błędu. Klasa nie ma publicznego konstruktora, więc wyjątek powstaje
/// przez refleksję: <c>SqlError</c> (konstruktor wewnętrzny), <c>SqlErrorCollection.Add</c> i <c>SqlException.CreateException</c>.
/// </summary>
internal static class SqlExceptionFactory
{
    public const int Deadlock = 1205;

    public static SqlException Create(int number, string message = "Transaction was deadlocked on lock resources with another process.")
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        var errorCtor = typeof(SqlError).GetConstructors(flags)
            .Where(c => c.GetParameters() is [{ ParameterType: var first }, ..] && first == typeof(int))
            .OrderByDescending(c => c.GetParameters().Length)
            .First();
        var arguments = errorCtor.GetParameters().Select(p => p.Name switch
        {
            "infoNumber" => (object?)number,
            "errorClass" => (byte)13,
            "errorMessage" => message,
            "server" => "test",
            "procedure" => string.Empty,
            _ => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null,
        }).ToArray();
        var error = (SqlError)errorCtor.Invoke(arguments);

        var errors = (SqlErrorCollection)typeof(SqlErrorCollection).GetConstructors(flags).Single(c => c.GetParameters().Length == 0).Invoke(null);
        typeof(SqlErrorCollection).GetMethod("Add", flags, [typeof(SqlError)])!.Invoke(errors, [error]);

        var create = typeof(SqlException).GetMethods(flags)
            .Where(m => m.Name == "CreateException" && m.GetParameters() is [{ ParameterType: var p0 }, { ParameterType: var p1 }] && p0 == typeof(SqlErrorCollection) && p1 == typeof(string))
            .Single();
        return (SqlException)create.Invoke(null, [errors, "16.0.0"])!;
    }
}

/// <summary>Wstrzymuje pierwsze polecenie, którego tekst spełnia warunek, do zwolnienia bramki (transakcja zostaje otwarta).</summary>
internal sealed class PauseBeforeCommand(Func<string, bool> matches) : DbCommandInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await PauseAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await PauseAsync(command);
        return result;
    }

    private async Task PauseAsync(DbCommand command)
    {
        if (matches(command.CommandText) && Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }
    }
}

/// <summary>
/// Wstrzymuje żądanie tuż po pierwszym zapytaniu, którego tekst spełnia warunek, do zwolnienia bramki: odczyt jest już
/// wykonany (transakcja otwarta), a to, co komenda robi dalej, jeszcze nie.
/// </summary>
internal sealed class PauseAfterCommand(Func<string, bool> matches) : DbCommandInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (matches(command.CommandText) && Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }

        return result;
    }
}

/// <summary>
/// Zapisuje teksty poleceń SQL wykonanych przez konteksty EF hosta; z <paramref name="matches"/> tylko polecenia, których
/// tekst spełnia warunek.
/// </summary>
internal sealed class CommandLog(Func<string, bool>? matches = null) : DbCommandInterceptor
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _commands = new();

    public string[] Commands => [.. _commands];

    private void Record(DbCommand command)
    {
        if (matches is null || matches(command.CommandText))
            _commands.Enqueue(command.CommandText);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Record(command);
        return ValueTask.FromResult(result);
    }
}

/// <summary>Sygnalizuje wykonanie pierwszego polecenia, którego tekst spełnia warunek (nie wstrzymuje go).</summary>
internal sealed class SignalAfterCommand(Func<string, bool> matches) : DbCommandInterceptor
{
    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (matches(command.CommandText))
            Reached.TrySetResult();
        return ValueTask.FromResult(result);
    }
}

/// <summary>
/// Wstrzymuje pierwszy zapis jednostki pracy hosta do zwolnienia bramki: komenda odczytała stan i podjęła decyzję, ale nic
/// jeszcze nie zapisała — tu mieści się zmiana wykonana przez kogoś innego.
/// </summary>
internal sealed class PauseBeforeSave : SaveChangesInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }

        return result;
    }
}

/// <summary>
/// Wstrzymuje żądanie tuż po pierwszym zatwierdzeniu transakcji hosta do zwolnienia bramki: zapis jest już widoczny dla
/// innych, a odpowiedź jeszcze nie powstała.
/// </summary>
internal sealed class PauseAfterCommit : DbTransactionInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }
    }
}

/// <summary>Wstrzymuje pierwsze zatwierdzenie transakcji hosta do zwolnienia bramki: zapisy są wykonane, transakcja otwarta.</summary>
internal sealed class PauseBeforeCommit : DbTransactionInterceptor
{
    private int _paused;

    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _paused, 1) == 0)
        {
            Reached.SetResult();
            await Release.Task;
        }

        return result;
    }
}

/// <summary>Każdy zapis jednostki pracy hosta przegrywa współbieżność (jak wiersz zmieniony od odczytu); liczy próby.</summary>
internal sealed class StaleSaves : SaveChangesInterceptor
{
    private int _attempts;

    public int Attempts => Volatile.Read(ref _attempts);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _attempts);
        throw new DbUpdateConcurrencyException("Wiersz zmienił się od odczytu.");
    }
}
