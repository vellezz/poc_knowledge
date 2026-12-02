using System.Collections.Concurrent;
using Materials.Contracts;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Reader.ReaderApi;
using static Materials.IntegrationTests.Search.SearchApi;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Dwa niezależne kanały outboxa na prawdziwych kontenerach (R5b): broker (RabbitMQ) i subskrybenci w procesie (indeksowanie
/// w Meilisearch). Awaria jednego nie wstrzymuje drugiego ani nie powoduje powtórnych publikacji na brokera. Wiadomości
/// odebrane z brokera liczy sonda z własną kolejką; „dokładnie raz” sprawdzamy wiadomością-wartownikiem opublikowaną
/// później z tego samego źródła — kolejność w źródle i FIFO kolejki gwarantują, że duplikat przyszedłby przed nią.
/// </summary>
[Collection("messaging")]
public class OutboxChannelsTests(MessagingFixture fixture) : IAsyncLifetime
{
    private static readonly TimeSpan Patience = MessagingFixture.Patience;
    private static readonly string PublishedExchange = "Materials.Contracts:" + nameof(ContentPublished);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly HttpClient _operator = fixture.App.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.App.Reader();
    private readonly List<WebApplicationFactory<Program>> _hosts = [];

    public async ValueTask InitializeAsync() => await fixture.App.ResetAsync();

    public async ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        foreach (var host in _hosts)
            await host.DisposeAsync();
    }

    [Fact]
    public async Task With_the_broker_stopped_a_catalog_change_still_reaches_search_and_is_published_once_after_the_broker_returns()
    {
        var (contentId, _) = await PublishAsync(_operator, "bez-brokera", Body("Melatonina", "Treść o śnie."));
        var row = await RowOfAsync(contentId);

        await fixture.StopBrokerAsync();
        try
        {
            (await fixture.Dispatcher.DispatchOnceAsync(Ct)).Should().Be(0, "broker jest niedostępny, więc wiersz nie jest skończony");

            (await _reader.SearchSlugsAsync("melatonina")).Should().Equal(["bez-brokera"], "indeksowanie nie czeka na brokera");
            var pending = await RowAsync(row.Id);
            pending.HandledAt.Should().NotBeNull();
            pending.PublishedAt.Should().BeNull("wiersz czeka na brokera");
            pending.SentAt.Should().BeNull();
        }
        finally
        {
            await fixture.StartBrokerAsync();
        }

        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), PublishedExchange);
        await DispatchUntilFinishedAsync(fixture.Dispatcher, row.Id);

        var sentinel = await PublishSentinelAsync(fixture.Dispatcher);
        (await ReceiveUntilAsync(probe, sentinel)).Should().Equal([row.Id, sentinel], "wiersz wychodzi na brokera dokładnie raz, z MessageId = id wiersza");
    }

    [Fact]
    public async Task With_meilisearch_paused_the_event_is_published_to_the_broker_exactly_once_and_search_catches_up_afterwards()
    {
        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), PublishedExchange);
        var (contentId, _) = await PublishAsync(_operator, "bez-silnika", Body("Kofeina", "Treść o kawie."));
        var row = await RowOfAsync(contentId);

        await fixture.App.PauseSearchEngineAsync();
        try
        {
            for (var cycle = 0; cycle < 3; cycle++)
                (await fixture.Dispatcher.DispatchOnceAsync(Ct)).Should().Be(0, "indeksowanie zawodzi, więc wiersz nie jest skończony");
            var pending = await RowAsync(row.Id);
            pending.PublishedAt.Should().NotBeNull("broker potwierdził publikację w pierwszym przebiegu");
            pending.HandledAt.Should().BeNull();
            pending.SentAt.Should().BeNull();
        }
        finally
        {
            await fixture.App.UnpauseSearchEngineAsync();
        }

        await DispatchUntilFinishedAsync(fixture.Dispatcher, row.Id);
        (await _reader.SearchSlugsAsync("kofeina")).Should().Equal("bez-silnika");

        var sentinel = await PublishSentinelAsync(fixture.Dispatcher);
        (await ReceiveUntilAsync(probe, sentinel)).Should().Equal([row.Id, sentinel],
            "trzy przebiegi z niedziałającym indeksowaniem i ponowienie po jego powrocie nie publikują wiadomości ponownie");
    }

    [Fact]
    public async Task With_both_down_then_the_broker_back_then_meilisearch_back_each_side_gets_every_row_once_in_order()
    {
        var recorder = new ScriptedSubscriber();
        var (host, dispatcher) = HostWith(recorder);
        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), PublishedExchange);
        var contents = new List<Guid>();
        foreach (var slug in new[] { "pierwszy", "drugi", "trzeci" })
            contents.Add((await PublishAsync(_operator, slug, Body($"Witamina {slug}", "Treść."))).ContentId);
        var rows = new List<Guid>();
        foreach (var contentId in contents)
            rows.Add((await RowOfAsync(contentId)).Id);

        await fixture.App.PauseSearchEngineAsync();
        try
        {
            await fixture.StopBrokerAsync();
            try
            {
                for (var cycle = 0; cycle < 2; cycle++)
                    (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
                recorder.Handled.Should().BeEmpty("indeksowanie (pierwszy subskrybent) zawodzi na pierwszym wierszu");
            }
            finally
            {
                await fixture.StartBrokerOnlyAsync();
            }

            await MessagingFixture.WaitUntilBusConnectedAsync(host);
            // Broker wrócił, Meilisearch nadal wstrzymany: każdy przebieg publikuje tylko to, czego broker jeszcze nie ma.
            for (var cycle = 0; cycle < 3; cycle++)
                (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0, "indeksowanie nadal zawodzi");
            recorder.Handled.Should().BeEmpty();
        }
        finally
        {
            await fixture.App.UnpauseSearchEngineAsync();
        }

        foreach (var id in rows)
            await DispatchUntilFinishedAsync(dispatcher, id);

        recorder.Handled.Should().Equal(contents, "subskrybenci dostają wiersze w kolejności, każdy raz");
        foreach (var slug in new[] { "pierwszy", "drugi", "trzeci" })
            (await _reader.SearchSlugsAsync($"witamina {slug}")).Should().Contain(slug);

        var sentinel = await PublishSentinelAsync(dispatcher);
        (await ReceiveUntilAsync(probe, sentinel)).Should().Equal([.. rows, sentinel], "broker dostaje wiersze w kolejności, każdy raz");
    }

    [Fact]
    public async Task A_subscriber_failing_in_the_middle_of_a_batch_keeps_both_channels_in_order_without_republishing()
    {
        var recorder = new ScriptedSubscriber();
        var (host, dispatcher) = HostWith(recorder);
        await MessagingFixture.WaitUntilBusConnectedAsync(host);
        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), PublishedExchange);
        var contents = new List<Guid>();
        foreach (var slug in new[] { "a1", "a2", "a3", "a4" })
            contents.Add((await PublishAsync(_operator, slug, Body($"Magnez {slug}", "Treść."))).ContentId);
        var rows = new List<Guid>();
        foreach (var contentId in contents)
            rows.Add((await RowOfAsync(contentId)).Id);
        recorder.FailOnceOn(contents[1]);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1, "tylko pierwszy wiersz przeszedł oba kanały");
        recorder.Handled.Should().Equal([contents[0]], "subskrybenci zatrzymują się na wierszu, który zawiódł");

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(3);
        recorder.Handled.Should().Equal(contents);

        var sentinel = await PublishSentinelAsync(dispatcher);
        (await ReceiveUntilAsync(probe, sentinel)).Should().Equal([.. rows, sentinel], "błąd subskrybenta nie publikuje wierszy ponownie");
    }

    /// <summary>Host z brokerem jak <see cref="MessagingFixture.Host"/> z dodatkowym subskrybentem (po indeksowaniu wyszukiwania).</summary>
    private (WebApplicationFactory<Program> Host, OutboxDispatcher Dispatcher) HostWith(ScriptedSubscriber subscriber)
    {
        var host = fixture.Host.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IEventSubscriber>(subscriber)));
        _hosts.Add(host);
        return (host, host.Services.GetRequiredService<OutboxDispatcher>());
    }

    /// <summary>Publikuje kolejny materiał i dostarcza go; zwraca id jego wiersza outboxa.</summary>
    private async Task<Guid> PublishSentinelAsync(OutboxDispatcher dispatcher)
    {
        var (contentId, _) = await PublishAsync(_operator, $"wartownik-{Guid.NewGuid():N}"[..20], Body("Wartownik", "Treść."));
        var row = await RowOfAsync(contentId);
        await DispatchUntilFinishedAsync(dispatcher, row.Id);
        return row.Id;
    }

    private async Task DispatchUntilFinishedAsync(OutboxDispatcher dispatcher, Guid rowId)
        => await Eventually.ThatAsync(async () =>
        {
            await dispatcher.DispatchOnceAsync(Ct);
            return (await RowAsync(rowId)).SentAt is not null;
        }, Patience, $"wiersz {rowId} dostarczony w obu kanałach");

    /// <summary>Wiadomości z sondy aż do wartownika włącznie (MessageId w kolejności odbioru).</summary>
    private static async Task<List<Guid>> ReceiveUntilAsync(BrokerProbe probe, Guid sentinel)
    {
        var received = new List<Guid>();
        while (received.LastOrDefault() != sentinel)
            received.Add((await probe.NextAsync(Patience)).MessageId);
        return received;
    }

    private Task<OutboxMessage> RowOfAsync(Guid contentId)
        => fixture.App.WithWriteModelAsync(db => db.OutboxMessages.AsNoTracking()
            .SingleAsync(m => m.Type == nameof(ContentPublished) && m.Payload.Contains(contentId.ToString()), Ct));

    private Task<OutboxMessage> RowAsync(Guid id)
        => fixture.App.WithWriteModelAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id, Ct));

    /// <summary>Subskrybent <see cref="ContentPublished"/> zapisujący id materiałów; potrafi raz zawieść na wskazanym.</summary>
    private sealed class ScriptedSubscriber : IEventSubscriber
    {
        private readonly ConcurrentQueue<Guid> _handled = new();
        private readonly ConcurrentDictionary<Guid, bool> _failOnce = new();

        public Guid[] Handled => [.. _handled];

        public void FailOnceOn(Guid contentId) => _failOnce[contentId] = true;

        public bool Handles(Type messageType) => messageType == typeof(ContentPublished);

        public Task HandleAsync(object message, CancellationToken ct)
        {
            var published = (ContentPublished)message;
            if (_failOnce.TryRemove(published.ContentId, out _))
                throw new InvalidOperationException("subskrybent zawiódł raz");
            _handled.Enqueue(published.ContentId);
            return Task.CompletedTask;
        }
    }
}
