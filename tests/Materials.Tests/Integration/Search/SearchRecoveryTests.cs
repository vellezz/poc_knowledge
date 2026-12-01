using System.Net;
using System.Text.Json;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Infrastructure.Search;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;
using static Materials.Tests.Integration.Search.SearchApi;

namespace Materials.Tests.Integration.Search;

/// <summary>
/// Odporność wyszukiwania na utratę indeksu w silniku w trakcie działania aplikacji (indeks usunięty, indeks założony
/// przez silnik z domyślnymi ustawieniami) oraz nieniszcząca przebudowa indeksu: wyniki kompletne w trakcie,
/// przycinanie nieaktualnych dokumentów, publikacje w trakcie przebudowy.
/// </summary>
[Collection("app")]
public class SearchRecoveryTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.Reader();
    private readonly List<WebApplicationFactory<Program>> _hosts = [];

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public async ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        foreach (var host in _hosts)
            await host.DisposeAsync();
    }

    private string PlIndex => $"/indexes/{fixture.IndexPrefix}pl";

    private async Task<(Guid ContentId, Guid VersionId)> PublishIndexedAsync(string slug, SaveVersionCommand command, string language = "pl")
    {
        var published = await PublishAsync(_operator, slug, command, language);
        await DispatchAllAsync();
        return published;
    }

    private async Task DispatchAllAsync()
    {
        while (await fixture.DispatchOnceAsync() > 0)
        {
        }
    }

    private Task DeleteIndexAsync() => fixture.EngineChangeAsync(HttpMethod.Delete, PlIndex);

    private async Task SettingsShouldBeRestoredAsync()
    {
        var settings = await fixture.EngineSettingsAsync("pl");
        settings.GetProperty("filterableAttributes").EnumerateArray().Select(a => a.GetString())
            .Should().BeEquivalentTo(["experiences", "type", "tagCodes", "level", "ageBand"]);
        settings.GetProperty("searchableAttributes").EnumerateArray().Select(a => a.GetString()).Should().Contain("bodyLemmas");
    }

    private async Task<HttpResponseMessage> ReindexAsync(HttpClient? client = null)
        => await (client ?? _operator).PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct);

    private static async Task<int> IndexedAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.GetProperty("indexed").GetInt32();
    }

    private WebApplicationFactory<Program> Host(WebApplicationFactory<Program> host)
    {
        _hosts.Add(host);
        return host;
    }

    // ---- Utracony indeks ----

    [Fact]
    public async Task Index_deleted_while_running_is_recreated_with_settings_by_the_next_publication()
    {
        await PublishIndexedAsync("stary", Body("Melatonina", "Treść."));
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("stary"); // ustawienia zapamiętane w procesie
        await DeleteIndexAsync();

        await PublishIndexedAsync("nowy", Body("Melatonina", "Treść."));
        await PublishIndexedAsync("nowy-fizjo", Body("Melatonina", "Treść.", ["fizjo"]));

        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("nowy");
        using var fizjo = fixture.Reader("fizjo");
        (await fizjo.SearchSlugsAsync("melatonina")).Should().Equal("nowy-fizjo");
        await SettingsShouldBeRestoredAsync();
    }

    [Fact]
    public async Task Index_deleted_while_running_then_searched_first_recovers()
    {
        await PublishIndexedAsync("stary", Body("Melatonina", "Treść."));
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("stary");
        await DeleteIndexAsync();

        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEmpty();
        (await _reader.SuggestOkAsync("melatonina")).Should().BeEmpty();

        await PublishIndexedAsync("nowy", Body("Melatonina", "Treść."));
        await PublishIndexedAsync("nowy-fizjo", Body("Melatonina", "Treść.", ["fizjo"]));
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("nowy");
        await SettingsShouldBeRestoredAsync();
    }

    [Fact]
    public async Task Index_recreated_by_the_engine_with_default_settings_is_repaired_on_search()
    {
        var (mental, _) = await PublishIndexedAsync("mental", Body("Melatonina", "Treść."));
        var (fizjo, _) = await PublishIndexedAsync("fizjo", Body("Melatonina", "Treść.", ["fizjo"]));
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("mental");
        var documents = new[] { (await fixture.EngineDocumentAsync("pl", mental))!.Value, (await fixture.EngineDocumentAsync("pl", fizjo))!.Value };

        // Silnik zakłada indeks sam przy zapisie dokumentów: bez atrybutów filtrowanych, więc filtr experience się nie da.
        await DeleteIndexAsync();
        await fixture.EngineChangeAsync(HttpMethod.Post, $"{PlIndex}/documents?primaryKey=contentId", JsonSerializer.Serialize(documents));

        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("mental");
        (await _reader.SuggestOkAsync("melatonina")).Select(s => s.GetProperty("slug").GetString()).Should().Equal("mental");
        await SettingsShouldBeRestoredAsync();
    }

    [Fact]
    public async Task Reindex_after_the_index_was_deleted_restores_settings_and_contents()
    {
        await PublishIndexedAsync("a", Body("Melatonina A", "Treść."));
        await PublishIndexedAsync("b", Body("Melatonina B", "Treść."));
        await PublishIndexedAsync("c-fizjo", Body("Melatonina C", "Treść.", ["fizjo"]));
        await DeleteIndexAsync();

        (await IndexedAsync(await ReindexAsync())).Should().Be(3);

        await SettingsShouldBeRestoredAsync();
        (await _reader.SearchSlugsAsync("melatonina")).Should().BeEquivalentTo(["a", "b"]);
    }

    [Fact]
    public async Task Other_engine_client_errors_on_the_query_path_are_503()
    {
        var failing = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(HttpStatusCode.BadRequest,
                """{"message":"coś nie tak","code":"some_engine_error","type":"invalid_request","link":""}"""))));
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), failing);

        foreach (var url in new[] { $"{Routes.Catalog.Search}?q=sen", $"{Routes.Catalog.Suggest}?q=sen" })
            await (await reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
    }

    // ---- Przebudowa indeksu ----

    [Fact]
    public async Task Reindex_with_the_engine_unreachable_is_503()
    {
        var down = Host(fixture.WithSetting("Meilisearch:Url", "http://127.0.0.1:9"));
        using var op = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"), down);

        await (await ReindexAsync(op)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
    }

    [Fact]
    public async Task Reindex_with_engine_client_errors_is_503()
    {
        var failing = Host(fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(HttpStatusCode.BadRequest,
                """{"message":"coś nie tak","code":"some_engine_error","type":"invalid_request","link":""}"""))));
        using var op = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"), failing);

        await (await ReindexAsync(op)).ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "search_unavailable");
    }

    [Fact]
    public async Task Reindex_prunes_documents_of_contents_that_are_not_published()
    {
        await PublishIndexedAsync("zostaje", Body("Melatonina", "Treść."));
        var (withdrawnId, withdrawnVersion) = await PublishIndexedAsync("wycofany", Body("Melatonina", "Treść."));
        await WithdrawAsync(_operator, withdrawnVersion); // bez dostarczenia zdarzenia: dokument nieaktualny
        var orphan = Guid.NewGuid();
        await fixture.EngineChangeAsync(HttpMethod.Post, $"{PlIndex}/documents", JsonSerializer.Serialize(new[]
        {
            new { contentId = orphan.ToString(), language = "pl", slug = "sierota", type = "article", title = "Melatonina",
                tagNames = Array.Empty<string>(), tagCodes = Array.Empty<string>(), bodyText = "", experiences = new[] { "mental" },
                publishedAt = 0, titleFolded = "melatonina", bodyFolded = "" },
        }));

        (await IndexedAsync(await ReindexAsync())).Should().Be(1);

        (await fixture.EngineDocumentAsync("pl", withdrawnId)).Should().BeNull();
        (await fixture.EngineDocumentAsync("pl", orphan)).Should().BeNull();
        (await _reader.SearchSlugsAsync("melatonina")).Should().Equal("zostaje");
    }

    [Fact]
    public async Task Results_stay_complete_while_a_reindex_is_in_progress()
    {
        await InsertManyPublishedAsync(fixture, "masowy", 150);
        (await IndexedAsync(await ReindexAsync())).Should().Be(150);
        (await CountAsync("masowy")).Should().Be(150);

        var gate = new DocumentWriteGate(holdAt: 2);
        var gated = Host(GatedHost(gate));
        using var op = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"), gated);
        var reindex = ReindexAsync(op);
        await gate.Held.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        (await CountAsync("masowy")).Should().Be(150, "przebudowa nienaruszonego indeksu nie może go opróżniać");

        gate.Release();
        (await IndexedAsync(await reindex)).Should().Be(150);
        (await CountAsync("masowy")).Should().Be(150);
    }

    [Fact]
    public async Task Publications_landing_during_a_reindex_end_up_indexed_in_their_current_state()
    {
        await InsertManyPublishedAsync(fixture, "masowy", 150);
        var (changedId, _) = await PublishIndexedAsync("zmieniany", Body("Melatonina stara", "Treść."));
        var (_, withdrawnVersion) = await PublishIndexedAsync("wycofywany", Body("Kofeina wycofana", "Treść."));
        (await IndexedAsync(await ReindexAsync())).Should().Be(152);

        var gate = new DocumentWriteGate(holdAt: 2);
        var gated = Host(GatedHost(gate));
        using var op = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"), gated);
        var reindex = ReindexAsync(op);
        await gate.Held.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        // W trakcie: nowy materiał z dostarczonym zdarzeniem (jest w silniku, ale nie na liście przebudowy) …
        await PublishIndexedAsync("nowy-dostarczony", Body("Kofeina A", "Treść."));
        // … oraz zmiany, których zdarzenia jeszcze nie dotarły: nowy materiał, nowa wersja, wycofanie.
        await PublishAsync(_operator, "nowy-czekajacy", Body("Kofeina B", "Treść."));
        await PublishVersionAsync(_operator, changedId, Body("Melatonina nowa", "Treść."));
        await WithdrawAsync(_operator, withdrawnVersion);

        gate.Release();
        (await IndexedAsync(await reindex)).Should().Be(152);

        (await _reader.SearchSlugsAsync("kofeina")).Should().BeEquivalentTo(["nowy-dostarczony", "nowy-czekajacy"]);
        var changed = (await fixture.EngineDocumentAsync("pl", changedId))!.Value;
        changed.GetProperty("title").GetString().Should().Be("Melatonina nowa");
        (await fixture.EngineDocumentAsync("pl", await IdOfAsync("wycofywany"))).Should().BeNull();
        (await fixture.EngineDocumentAsync("pl", await IdOfAsync("nowy-czekajacy"))).Should().NotBeNull();
    }

    private Task<Guid> IdOfAsync(string slug)
        => fixture.WithCatalogAsync(db => Task.FromResult(db.Contents.Where(c => c.Slug == slug).Select(c => c.Id).Single()));

    private async Task<int> CountAsync(string q)
        => (await _reader.WalkAsync($"{Routes.Catalog.Search}?q={q}&limit=50")).Sum(p => p.Count);

    /// <summary>Host, w którym zapisy dokumentów do silnika przechodzą przez bramkę (wstrzymanie przebudowy między partiami).</summary>
    private WebApplicationFactory<Program> GatedHost(DocumentWriteGate gate)
        => fixture.WithServices(services => services.AddHttpClient(MeilisearchIndex.HttpClientName)
                .AddHttpMessageHandler(() => new DocumentWriteGateHandler(gate)))
            // Wstrzymany zapis liczy się do limitu czasu żądania (bramka jest za EngineFailureHandler).
            .WithWebHostBuilder(b => b.UseSetting("Meilisearch:RequestTimeout", "00:01:00"));

    /// <summary>Zatrzymuje N-ty zapis dokumentów (POST …/documents) do czasu <see cref="Release"/>.</summary>
    private sealed class DocumentWriteGate(int holdAt)
    {
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _writes;

        public Task Held => _held.Task;

        public void Release() => _released.TrySetResult();

        public async Task PassAsync(CancellationToken ct)
        {
            if (Interlocked.Increment(ref _writes) == holdAt)
            {
                _held.TrySetResult();
                await _released.Task.WaitAsync(TimeSpan.FromSeconds(60), ct);
            }
        }
    }

    private sealed class DocumentWriteGateHandler(DocumentWriteGate gate) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath.EndsWith("/documents", StringComparison.Ordinal))
                await gate.PassAsync(cancellationToken);
            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class StubHandler(HttpStatusCode status, string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
    }
}
