using System.Data.Common;
using System.Reflection;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Tests.Integration.Infrastructure;

internal static class CatalogInterception
{
    /// <summary>Osobny host aplikacji, którego <see cref="CatalogDbContext"/> ma dodatkowy interceptor.</summary>
    public static WebApplicationFactory<Program> WithCatalogInterceptor(this MaterialsAppFixture fixture, IInterceptor interceptor)
        => fixture.WithServices(services => services.ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(interceptor)));

    /// <summary>Jak wyżej, ale na bazie podanego hosta (np. <see cref="MaterialsAppFixture.WithConnectionString"/>).</summary>
    public static WebApplicationFactory<Program> WithCatalogInterceptor(this WebApplicationFactory<Program> host, IInterceptor interceptor)
        => host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(interceptor))));
}

internal static class ActivityInterception
{
    /// <summary>Osobny host aplikacji, którego <see cref="ActivityDbContext"/> ma dodatkowy interceptor.</summary>
    public static WebApplicationFactory<Program> WithActivityInterceptor(this MaterialsAppFixture fixture, IInterceptor interceptor)
        => fixture.WithServices(services => services.ConfigureDbContext<ActivityDbContext>(options => options.AddInterceptors(interceptor)));

    /// <summary>Jak wyżej, ale na bazie podanego hosta (np. z innym interceptorem).</summary>
    public static WebApplicationFactory<Program> WithActivityInterceptor(this WebApplicationFactory<Program> host, IInterceptor interceptor)
        => host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<ActivityDbContext>(options => options.AddInterceptors(interceptor))));
}

/// <summary>Liczy polecenia SQL wykonane przez <see cref="CatalogDbContext"/> hosta (szukanie zapytań per pozycja, N+1).</summary>
internal sealed class CommandCounter : DbCommandInterceptor
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Reset() => Interlocked.Exchange(ref _count, 0);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Interlocked.Increment(ref _count);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Wykonuje akcję w osobnym hoście z licznikiem (klient czytelnika mental/pl): raz na rozgrzewkę, raz liczoną.
    /// Zwraca wynik drugiego wykonania i liczbę jego poleceń.
    /// </summary>
    public static async Task<(T Result, int Commands)> CountAsync<T>(MaterialsAppFixture fixture, Func<HttpClient, Task<T>> action)
    {
        var counter = new CommandCounter();
        await using var factory = fixture.WithCatalogInterceptor(counter);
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

/// <summary>Zapisuje teksty poleceń SQL wykonanych przez kontekst hosta.</summary>
internal sealed class CommandLog : DbCommandInterceptor
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _commands = new();

    public string[] Commands => [.. _commands];

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        _commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        _commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _commands.Enqueue(command.CommandText);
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
