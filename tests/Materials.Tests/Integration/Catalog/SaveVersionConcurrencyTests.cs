using System.Data.Common;
using System.Net;
using Materials.Catalog.Application.Versions;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

/// <summary>
/// Deterministyczne przeplecenia dwóch zapisów tej samej wersji z tym samym <c>If-Match</c>: zapis B jest wstrzymywany
/// przez interceptor EF w wybranym miejscu, a w tym czasie zapis A idzie przez HTTP. Sprawdza ścieżkę bazodanową
/// (zajęcie wiersza), której nie widać, gdy przegrany odpada już na porównaniu rowVersion w pamięci.
/// </summary>
[Collection("app")]
public class SaveVersionConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author"));

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        await AddTagAsync(fixture, "a");
        await AddTagAsync(fixture, "b");
    }

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        return ValueTask.CompletedTask;
    }

    // Bez wspólnych kluczy naturalnych między A i B: wynik zależy wyłącznie od zajęcia wiersza wersji,
    // a nie od przypadkowego naruszenia indeksu unikalnego na wierszach podrzędnych.
    private static SaveVersionCommand CommandFor(string who) => Command($"Treść {who}.") with { Tags = [who] };

    /// <summary>Serwis zapisu na własnym kontekście z podanymi interceptorami (poza kontenerem DI aplikacji).</summary>
    private (CatalogDbContext Db, ContentVersionService Service) ServiceWith(IInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDbContext.Configure(options, fixture.Service<IConfiguration>().GetConnectionString("Materials")!);
        options.AddInterceptors(interceptor);
        var db = new CatalogDbContext(options.Options);
        return (db, new ContentVersionService(db, TimeProvider.System));
    }

    [Fact]
    public async Task A_save_that_passed_the_in_memory_check_before_a_competing_commit_is_rejected_by_the_row_claim()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var gate = new PauseBeforeFirstUpdate();
        var (db, service) = ServiceWith(gate);
        await using var _ = db;

        // B: wczytał wersję z aktualnym rowVersion i zatrzymał się tuż przed zajęciem wiersza.
        var saveB = Task.Run(() => service.SaveAsync(versionId, Convert.FromBase64String(rowVersion), CommandFor("b"), "b", Ct), Ct);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        // A: pełny zapis z tym samym If-Match wygrywa.
        var responseA = await SaveAsync(_author, versionId, rowVersion, CommandFor("a"));
        responseA.StatusCode.Should().Be(HttpStatusCode.OK);

        gate.Release.SetResult();
        var resultB = await saveB.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        resultB.IsSuccess.Should().BeFalse();
        resultB.Failure!.Code.Should().Be("concurrency_conflict");
        var version = await LoadVersionAsync(fixture, versionId);
        version.BodyMarkdown.Should().Be("Treść a.");
        version.Tags.Select(t => t.TagCode).Should().Equal("a");
    }

    [Fact]
    public async Task A_save_holding_the_claim_makes_a_competing_save_wait_and_then_conflict()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_author);
        var gate = new PauseBeforeSaveChanges();
        var (db, service) = ServiceWith(gate);
        await using var _ = db;

        // B: zajął wiersz wersji (w transakcji) i zatrzymał się przed zapisem kolekcji.
        var saveB = Task.Run(() => service.SaveAsync(versionId, Convert.FromBase64String(rowVersion), CommandFor("b"), "b", Ct), Ct);
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        // A: startuje w trakcie i musi czekać na blokadę B.
        var saveA = SaveAsync(_author, versionId, rowVersion, CommandFor("a"));
        await Task.Delay(300, Ct);
        saveA.IsCompleted.Should().BeFalse("wiersz wersji jest zajęty przez B");

        gate.Release.SetResult();
        var resultB = await saveB.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var responseA = await saveA.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        resultB.IsSuccess.Should().BeTrue();
        await responseA.ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        var version = await LoadVersionAsync(fixture, versionId);
        version.BodyMarkdown.Should().Be("Treść b.");
        version.Tags.Select(t => t.TagCode).Should().Equal("b");
        version.RowVersion.Should().Equal(resultB.Value.RowVersion, "zwrócony rowVersion jest końcowy");
    }

    /// <summary>Wstrzymuje pierwsze polecenie UPDATE (zajęcie wiersza wersji) do zwolnienia bramki.</summary>
    private sealed class PauseBeforeFirstUpdate : DbCommandInterceptor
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

    /// <summary>Wstrzymuje <c>SaveChanges</c> (po zajęciu wiersza, przed zapisem) do zwolnienia bramki.</summary>
    private sealed class PauseBeforeSaveChanges : SaveChangesInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Reached.TrySetResult();
            await Release.Task;
            return result;
        }
    }
}
