using System.Text.Json;
using Materials.Infrastructure.Persistence.Write;
using Materials.Contracts;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Materials.IntegrationTests.Outbox;

[Collection("app")]
public class OutboxDispatcherTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset T0 = DateTimeOffset.UtcNow.AddHours(-1);

    private readonly List<WebApplicationFactory<Program>> _hosts = [];

    private string _connectionString = string.Empty;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _connectionString = await fixture.WithWriteModelAsync(db => Task.FromResult(db.Database.GetConnectionString()!));
        await DropSecondTableAsync();
        await ExecuteAsync(
            $"CREATE SCHEMA [{SecondOutboxContext.Schema}]",
            $"CREATE TABLE [{SecondOutboxContext.Schema}].[{SecondOutboxContext.Table}] ("
            + "[tsm_id] uniqueidentifier NOT NULL PRIMARY KEY, [tsm_type] nvarchar(200) NOT NULL, [tsm_payload] nvarchar(max) NOT NULL, "
            + "[tsm_created_at] datetime2 NOT NULL, [tsm_published_at] datetime2 NULL, [tsm_handled_at] datetime2 NULL, [tsm_sent_at] datetime2 NULL)");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
            await host.DisposeAsync();
        await DropSecondTableAsync();
    }

    private async Task DropSecondTableAsync() => await ExecuteAsync(
        $"IF OBJECT_ID(N'[{SecondOutboxContext.Schema}].[{SecondOutboxContext.Table}]') IS NOT NULL DROP TABLE [{SecondOutboxContext.Schema}].[{SecondOutboxContext.Table}]",
        $"IF SCHEMA_ID(N'{SecondOutboxContext.Schema}') IS NOT NULL DROP SCHEMA [{SecondOutboxContext.Schema}]");

    private SecondOutboxContext NewSecondContext()
        => new(new DbContextOptionsBuilder<SecondOutboxContext>().UseSqlServer(_connectionString).Options);

    private async Task ExecuteAsync(params string[] statements)
    {
        await using var db = NewSecondContext();
        foreach (var sql in statements)
            await db.Database.ExecuteSqlRawAsync(sql, Ct);
    }

    /// <summary>Host z podmienionym transportem, subskrybentami i (opcjonalnie) drugim źródłem outboxa; Outbox:Enabled=false z fixture.</summary>
    private OutboxDispatcher Host(
        RecordingTransport transport, IEnumerable<RecordingSubscriber>? subscribers = null, bool secondSource = false,
        Action<IServiceCollection>? configure = null)
    {
        var host = fixture.WithServices(services =>
        {
            services.AddSingleton<IEventTransport>(transport);
            foreach (var subscriber in subscribers ?? [])
                services.AddSingleton<IEventSubscriber>(subscriber);
            if (secondSource)
            {
                services.AddDbContext<SecondOutboxContext>(o => o.UseSqlServer(_connectionString));
                services.AddEfOutboxSource<SecondOutboxContext>("second");
            }

            configure?.Invoke(services);
        });
        _hosts.Add(host);
        return host.Services.GetRequiredService<OutboxDispatcher>();
    }

    private static ContentWithdrawn Event(string slug = "sen") => new(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), slug, Guid.NewGuid(), "pl");

    private static OutboxMessage Row(object payload, DateTimeOffset createdAt, string? type = null) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = type ?? payload.GetType().Name,
        Payload = JsonSerializer.Serialize(payload, payload.GetType(), JsonSerializerOptions.Web),
        CreatedAt = createdAt,
    };

    private async Task<OutboxMessage[]> SeedCatalogAsync(params OutboxMessage[] rows)
    {
        await fixture.WithWriteModelAsync(async db =>
        {
            db.Set<OutboxMessage>().AddRange(rows);
            await db.SaveChangesAsync(Ct);
        });
        return rows;
    }

    private async Task<OutboxMessage[]> SeedSecondAsync(params OutboxMessage[] rows)
    {
        await using var db = NewSecondContext();
        db.Set<OutboxMessage>().AddRange(rows);
        await db.SaveChangesAsync(Ct);
        return rows;
    }

    private Task<Dictionary<Guid, DateTimeOffset?>> CatalogSentAsync()
        => fixture.WithWriteModelAsync(async db => await db.Set<OutboxMessage>().AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.SentAt, Ct));

    private async Task<Dictionary<Guid, DateTimeOffset?>> SecondSentAsync()
    {
        await using var db = NewSecondContext();
        return await db.Set<OutboxMessage>().AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.SentAt, Ct);
    }

    [Fact]
    public async Task Message_goes_to_the_transport_and_every_matching_subscriber_then_gets_sent_at()
    {
        var transport = new RecordingTransport();
        var matching = new RecordingSubscriber(typeof(ContentWithdrawn));
        var other = new RecordingSubscriber(typeof(ContentPublished));
        var dispatcher = Host(transport, [matching, other, new RecordingSubscriber()]);
        var evt = Event();
        var row = (await SeedCatalogAsync(Row(evt, T0)))[0];

        var delivered = await dispatcher.DispatchOnceAsync(Ct);

        delivered.Should().Be(1);
        transport.Published.Should().Equal(row.Id);
        matching.Handled.Should().Equal(evt);
        other.Handled.Should().BeEmpty();
        var sent = await CatalogSentAsync();
        sent[row.Id].Should().NotBeNull().And.BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        sent[row.Id]!.Value.Offset.Should().Be(TimeSpan.Zero);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
        transport.Published.Should().HaveCount(1);
    }

    [Fact]
    public async Task Delivered_message_is_the_deserialised_contract_record()
    {
        object? seen = null;
        var transport = new RecordingTransport { OnPublish = (_, m, _) => { seen = m; return Task.CompletedTask; } };
        var dispatcher = Host(transport);
        var evt = Event();
        await SeedCatalogAsync(Row(evt, T0));

        await dispatcher.DispatchOnceAsync(Ct);

        seen.Should().Be(evt);
    }

    [Fact]
    public async Task Messages_of_one_source_go_out_in_created_at_order_regardless_of_insert_order()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport);
        var third = Row(Event(), T0.AddMinutes(3));
        var first = Row(Event(), T0.AddMinutes(1));
        var second = Row(Event(), T0.AddMinutes(2));
        await SeedCatalogAsync(third, first, second);

        await dispatcher.DispatchOnceAsync(Ct);

        transport.Published.Should().Equal(first.Id, second.Id, third.Id);
    }

    [Fact]
    public async Task Rows_with_equal_created_at_are_ordered_by_id()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport);
        var rows = Enumerable.Range(0, 5).Select(_ => Row(Event(), T0)).ToArray();
        await SeedCatalogAsync([.. rows.Reverse()]);

        await dispatcher.DispatchOnceAsync(Ct);

        transport.Published.Should().Equal(rows.OrderBy(r => new System.Data.SqlTypes.SqlGuid(r.Id)).Select(r => r.Id));
    }

    [Fact]
    public async Task A_pass_takes_at_most_batch_size_messages_per_source_oldest_first()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport, configure: s => s.Configure<OutboxOptions>(o => o.BatchSize = 2));
        var rows = Enumerable.Range(0, 5).Select(i => Row(Event(), T0.AddMinutes(i))).ToArray();
        await SeedCatalogAsync([.. rows.Reverse()]);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);
        transport.Published.Should().Equal(rows[0].Id, rows[1].Id);
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);
        transport.Published.Should().Equal(rows.Select(r => r.Id));
    }

    [Fact]
    public async Task Failing_transport_keeps_sent_at_null_blocks_later_messages_and_the_next_pass_delivers_the_backlog()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport);
        var rows = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)), Row(Event(), T0.AddMinutes(3)));
        transport.OnPublish = (id, _, _) => id == rows[1].Id ? throw new InvalidOperationException("broker down") : Task.CompletedTask;

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);

        var sent = await CatalogSentAsync();
        sent[rows[0].Id].Should().NotBeNull("wcześniej dostarczona wiadomość zachowuje SentAt");
        sent[rows[1].Id].Should().BeNull();
        sent[rows[2].Id].Should().BeNull("kolejność: późniejsza wiadomość czeka na zaległą");
        transport.Published.Should().Equal(rows[0].Id);

        transport.OnPublish = null;
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);
        transport.Published.Should().Equal(rows.Select(r => r.Id));
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
    }

    [Fact]
    public async Task Failing_subscriber_keeps_sent_at_null_and_retrying_it_does_not_republish_to_the_transport()
    {
        // R5b: zastępuje test „…_the_message_is_republished_on_retry”, który utrwalał sprzężenie kanałów (ponowna publikacja).
        var transport = new RecordingTransport();
        var subscriber = new RecordingSubscriber { Fail = true };
        var dispatcher = Host(transport, [subscriber]);
        var rows = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);

        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v == null);
        transport.Published.Should().Equal(rows[0].Id, rows[1].Id); // kanał transportu nie czeka na subskrybentów

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
        transport.Published.Should().HaveCount(2, "ponowienie subskrybentów nie publikuje ponownie");

        subscriber.Fail = false;
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);
        transport.Published.Should().Equal(rows[0].Id, rows[1].Id);
        subscriber.Handled.Should().HaveCount(2);
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
    }

    [Fact]
    public async Task Failing_transport_does_not_stop_subscribers_and_after_recovery_publishes_the_backlog_once_in_order()
    {
        var transport = new RecordingTransport { OnPublish = (_, _, _) => throw new InvalidOperationException("broker down") };
        var subscriber = new RecordingSubscriber(typeof(ContentWithdrawn));
        var dispatcher = Host(transport, [subscriber]);
        var events = Enumerable.Range(0, 3).Select(_ => Event()).ToArray();
        var rows = await SeedCatalogAsync([.. events.Select((e, i) => Row(e, T0.AddMinutes(i))).Reverse()]);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0, "żaden wiersz nie przeszedł obu kanałów");

        subscriber.Handled.Should().Equal(events, "subskrybenci dostają wszystko w kolejności mimo niedziałającego transportu");
        var states = await CatalogStatesAsync();
        states.Values.Should().OnlyContain(s => s.HandledAt != null && s.PublishedAt == null && s.SentAt == null);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
        subscriber.Handled.Should().HaveCount(3, "kanał subskrybentów nie powtarza dostarczonych wiadomości");

        transport.OnPublish = null;
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(3);
        transport.Published.Should().Equal(rows.OrderBy(r => r.CreatedAt).Select(r => r.Id));
        subscriber.Handled.Should().HaveCount(3);
        states = await CatalogStatesAsync();
        states.Values.Should().OnlyContain(s => s.PublishedAt != null && s.HandledAt != null && s.SentAt != null);
        states.Values.Should().OnlyContain(s => s.SentAt == s.PublishedAt, "wiersz kończy kanał, który dostarczył go jako drugi");
    }

    [Fact]
    public async Task Each_channel_stops_at_its_own_failing_row_and_resumes_from_it_in_order()
    {
        var events = Enumerable.Range(0, 4).Select(_ => Event()).ToArray();
        var rows = await SeedCatalogAsync([.. events.Select((e, i) => Row(e, T0.AddMinutes(i)))]);
        var transport = new RecordingTransport
        {
            OnPublish = (id, _, _) => id == rows[1].Id ? throw new InvalidOperationException("broker down") : Task.CompletedTask,
        };
        var subscriber = new RecordingSubscriber { FailWhen = m => Equals(m, events[2]) };
        var dispatcher = Host(transport, [subscriber]);

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1, "tylko pierwszy wiersz przeszedł oba kanały");

        transport.Published.Should().Equal(rows[0].Id);
        subscriber.Handled.Should().Equal(events[0], events[1]);
        var states = await CatalogStatesAsync();
        states[rows[0].Id].SentAt.Should().NotBeNull();
        states[rows[1].Id].Should().Match<ChannelStates>(s => s.HandledAt != null && s.PublishedAt == null && s.SentAt == null);
        states[rows[2].Id].Should().Match<ChannelStates>(s => s.HandledAt == null && s.PublishedAt == null);
        states[rows[3].Id].Should().Match<ChannelStates>(s => s.HandledAt == null && s.PublishedAt == null);

        transport.OnPublish = null;
        subscriber.FailWhen = null;
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(3);

        transport.Published.Should().Equal(rows.Select(r => r.Id), "transport: każdy wiersz raz, w kolejności");
        subscriber.Handled.Should().Equal(events, "subskrybenci: każdy wiersz raz, w kolejności");
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
    }

    [Fact]
    public async Task Background_loop_keeps_feeding_subscribers_while_the_transport_keeps_failing_and_backs_off_only_the_transport()
    {
        var attempts = new System.Collections.Concurrent.ConcurrentQueue<Guid>();
        var transport = new RecordingTransport
        {
            OnPublish = (id, _, _) =>
            {
                attempts.Enqueue(id);
                throw new InvalidOperationException("broker down");
            },
        };
        var handled = new System.Collections.Concurrent.ConcurrentDictionary<Guid, TaskCompletionSource>();
        TaskCompletionSource Signal(ContentWithdrawn e) => handled.GetOrAdd(e.EventId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        var subscriber = new SignallingSubscriber(m => Signal((ContentWithdrawn)m).TrySetResult());
        var first = Event();
        var row = (await SeedCatalogAsync(Row(first, T0)))[0];

        var host = fixture.WithServices(s =>
            {
                s.AddSingleton<IEventTransport>(transport);
                s.AddSingleton<IEventSubscriber>(subscriber);
            })
            .WithWebHostBuilder(b => b.UseSetting("Outbox:Enabled", "true").UseSetting("Outbox:PollInterval", "00:00:00.050"));
        _hosts.Add(host);
        _ = host.Services;

        await Signal(first).Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
        // Transport zawiódł kilka razy z rzędu, więc jego kanał czeka z narastającą przerwą (≥ 400 ms po trzecim błędzie).
        await Materials.IntegrationTests.Messaging.Eventually.ThatAsync(
            () => Task.FromResult(attempts.Count >= 3), TimeSpan.FromSeconds(60), "trzy nieudane publikacje");

        var second = Event();
        await SeedCatalogAsync(Row(second, T0.AddSeconds(1)));
        await Signal(second).Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);

        attempts.Should().OnlyContain(id => id == row.Id, "transport stoi na najstarszym niewysłanym wierszu");
        // Z podwajaną przerwą (od 100 ms) w 60 s mieści się najwyżej ~11 prób; bez niej — jedna co 50 ms.
        attempts.Count.Should().BeLessThan(15, "kanał transportu ponawia z narastającą przerwą");
        var states = await CatalogStatesAsync();
        states.Values.Should().OnlyContain(s => s.HandledAt != null && s.PublishedAt == null);
    }

    private sealed record ChannelStates(DateTimeOffset? PublishedAt, DateTimeOffset? HandledAt, DateTimeOffset? SentAt);

    private Task<Dictionary<Guid, ChannelStates>> CatalogStatesAsync()
        => fixture.WithWriteModelAsync(async db => await db.Set<OutboxMessage>().AsNoTracking()
            .ToDictionaryAsync(m => m.Id, m => new ChannelStates(m.PublishedAt, m.HandledAt, m.SentAt), Ct));

    /// <summary>Subskrybent wołający zadaną akcję po każdej obsłużonej wiadomości.</summary>
    private sealed class SignallingSubscriber(Action<object> onHandled) : IEventSubscriber
    {
        public bool Handles(Type messageType) => true;

        public Task HandleAsync(object message, CancellationToken ct)
        {
            onHandled(message);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Unknown_type_and_unreadable_payload_stop_the_source_without_crashing_the_pass()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport);
        var rows = await SeedCatalogAsync(
            Row(Event(), T0.AddMinutes(1)),
            Row(Event(), T0.AddMinutes(2), type: "NoSuchEvent"),
            Row(Event(), T0.AddMinutes(3)));

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);
        var sent = await CatalogSentAsync();
        sent[rows[0].Id].Should().NotBeNull();
        sent[rows[1].Id].Should().BeNull();
        sent[rows[2].Id].Should().BeNull();

        await fixture.WithWriteModelAsync(async db =>
        {
            var bad = await db.Set<OutboxMessage>().SingleAsync(m => m.Id == rows[1].Id, Ct);
            bad.Type = nameof(ContentWithdrawn);
            bad.Payload = "{ not json";
            await db.SaveChangesAsync(Ct);
        });

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
        (await CatalogSentAsync())[rows[1].Id].Should().BeNull();
        transport.Published.Should().Equal(rows[0].Id);
    }

    [Fact]
    public async Task Delivery_failure_is_logged_at_error_with_id_type_and_source_but_never_the_payload()
    {
        var logs = new CapturingLoggerProvider();
        var transport = new RecordingTransport { OnPublish = (_, _, _) => throw new InvalidOperationException("broker down") };
        var dispatcher = Host(transport, configure: s => s.AddLogging(b => b.AddProvider(logs)));
        var row = (await SeedCatalogAsync(Row(Event("tajny-slug-w-tresci"), T0)))[0];

        await dispatcher.DispatchOnceAsync(Ct);

        var error = logs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Category.Contains("OutboxDispatcher")).Subject;
        error.Message.Should().Contain(row.Id.ToString()).And.Contain("ContentWithdrawn").And.Contain("materials");
        logs.Entries.Should().NotContain(e => e.Message.Contains("tajny-slug-w-tresci"));
    }

    [Fact]
    public async Task One_pass_dispatches_both_sources_ordered_per_source_and_returns_the_total()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport, secondSource: true);
        var catalog = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(2)), Row(Event(), T0.AddMinutes(1)));
        var second = await SeedSecondAsync(Row(Event(), T0.AddMinutes(4)), Row(Event(), T0.AddMinutes(3)), Row(Event(), T0.AddMinutes(5)));

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(5);

        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
        (await SecondSentAsync()).Values.Should().OnlyContain(v => v != null);
        var published = transport.Published;
        published.Where(id => catalog.Any(c => c.Id == id)).Should().Equal(catalog.OrderBy(c => c.CreatedAt).Select(c => c.Id));
        published.Where(id => second.Any(c => c.Id == id)).Should().Equal(second.OrderBy(c => c.CreatedAt).Select(c => c.Id));
    }

    [Fact]
    public async Task A_failing_source_does_not_block_another_source()
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport, secondSource: true);
        var catalog = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));
        var second = await SeedSecondAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));
        transport.OnPublish = (id, _, _) => id == catalog[0].Id ? throw new InvalidOperationException("poison") : Task.CompletedTask;

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);

        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v == null);
        (await SecondSentAsync()).Values.Should().OnlyContain(v => v != null);
        transport.Published.Should().BeEquivalentTo(second.Select(r => r.Id));
    }

    [Fact]
    public async Task Deadlock_victim_ends_the_pass_without_throwing_and_the_next_pass_retries()
    {
        var transport = new RecordingTransport();
        var commands = new FailingCommands(() => SqlExceptionFactory.Create(SqlExceptionFactory.Deadlock));
        var dispatcher = Host(transport, configure: s => s.ConfigureDbContext<MaterialsWriteDbContext>(o => o.AddInterceptors(commands)));
        var row = (await SeedCatalogAsync(Row(Event(), T0)))[0];

        commands.Arm();
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
        commands.Disarm();

        (await CatalogSentAsync())[row.Id].Should().BeNull();
        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);
        (await CatalogSentAsync())[row.Id].Should().NotBeNull();
    }

    [Fact]
    public async Task Two_parallel_passes_never_deliver_the_same_message_twice()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new RecordingTransport
        {
            OnPublish = async (_, _, ct) =>
            {
                reached.TrySetResult();
                await gate.Task.WaitAsync(ct);
            },
        };
        var dispatcher = Host(transport);
        var rows = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)), Row(Event(), T0.AddMinutes(3)));

        var first = dispatcher.DispatchOnceAsync(Ct);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        // Pierwszy przebieg trzyma blokadę źródła (sp_getapplock) wewnątrz dostarczania; drugi kończy się pustym wynikiem.
        var second = await dispatcher.DispatchOnceAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
        second.Should().Be(0);
        transport.Published.Should().BeEmpty();

        gate.SetResult();
        (await first).Should().Be(3);
        transport.Published.Should().Equal(rows.Select(r => r.Id));
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
    }

    [Fact]
    public async Task Two_instances_with_a_backlog_larger_than_the_batch_deliver_in_order_across_passes()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new RecordingTransport
        {
            OnPublish = async (_, _, ct) =>
            {
                reached.TrySetResult();
                await gate.Task.WaitAsync(ct);
            },
        };
        var a = Host(transport, configure: s => s.Configure<OutboxOptions>(o => o.BatchSize = 2));
        var b = Host(transport, configure: s => s.Configure<OutboxOptions>(o => o.BatchSize = 2));
        var rows = Enumerable.Range(0, 6).Select(i => Row(Event(), T0.AddMinutes(i))).ToArray();
        await SeedCatalogAsync([.. rows.Reverse()]);

        var first = a.DispatchOnceAsync(Ct);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        (await b.DispatchOnceAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct)).Should().Be(0);
        transport.Published.Should().BeEmpty();

        gate.SetResult();
        (await first).Should().Be(2);
        (await b.DispatchOnceAsync(Ct)).Should().Be(2);
        (await a.DispatchOnceAsync(Ct)).Should().Be(2);
        (await b.DispatchOnceAsync(Ct)).Should().Be(0);
        transport.Published.Should().Equal(rows.Select(r => r.Id));
    }

    [Fact]
    public async Task When_the_first_instance_fails_on_its_first_row_the_second_sends_nothing_later()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new RecordingTransport
        {
            OnPublish = async (_, _, ct) =>
            {
                reached.TrySetResult();
                await gate.Task.WaitAsync(ct);
                throw new InvalidOperationException("broker down");
            },
        };
        var a = Host(transport, configure: s => s.Configure<OutboxOptions>(o => o.BatchSize = 2));
        var b = Host(transport, configure: s => s.Configure<OutboxOptions>(o => o.BatchSize = 2));
        await SeedCatalogAsync([.. Enumerable.Range(0, 6).Select(i => Row(Event(), T0.AddMinutes(i)))]);

        var first = a.DispatchOnceAsync(Ct);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        (await b.DispatchOnceAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct)).Should().Be(0);

        gate.SetResult();
        (await first).Should().Be(0);

        transport.Published.Should().BeEmpty();
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v == null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_claim_waits_for_an_uncommitted_earlier_row_then_sends_it_first_or_proceeds_after_rollback(bool commit)
    {
        var transport = new RecordingTransport();
        var dispatcher = Host(transport);
        var later = (await SeedCatalogAsync(Row(Event(), T0.AddMinutes(5))))[0];
        var earlier = Row(Event(), T0.AddMinutes(1));

        await using var scope = fixture.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>();
        await using var publishTransaction = await publisher.Database.BeginTransactionAsync(Ct);
        publisher.Set<OutboxMessage>().Add(earlier);
        await publisher.SaveChangesAsync(Ct);

        var pass = dispatcher.DispatchOnceAsync(Ct);
        await Task.Delay(TimeSpan.FromSeconds(1.5), Ct);
        pass.IsCompleted.Should().BeFalse("zapytanie czeka na niezatwierdzony wiersz zamiast go pominąć");
        transport.Published.Should().BeEmpty();

        if (commit)
            await publishTransaction.CommitAsync(Ct);
        else
            await publishTransaction.RollbackAsync(Ct);

        (await pass.WaitAsync(TimeSpan.FromSeconds(30), Ct)).Should().Be(commit ? 2 : 1);
        transport.Published.Should().Equal(commit ? [earlier.Id, later.Id] : [later.Id]);
    }

    [Fact]
    public async Task Delivery_that_exceeds_the_timeout_is_a_failure_and_the_message_stays_unsent()
    {
        var logs = new CapturingLoggerProvider();
        var transport = new RecordingTransport { OnPublish = (_, _, ct) => Task.Delay(Timeout.Infinite, ct) };
        var dispatcher = Host(transport, configure: s =>
        {
            s.Configure<OutboxOptions>(o => o.DeliveryTimeout = TimeSpan.FromSeconds(1));
            s.AddLogging(b => b.AddProvider(logs));
        });
        var rows = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));

        (await dispatcher.DispatchOnceAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct)).Should().Be(0);

        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v == null);
        logs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Message.Contains(rows[0].Id.ToString()));
    }

    [Fact]
    public async Task Failing_subscriber_with_its_own_DbContext_persists_nothing_and_earlier_marks_survive()
    {
        var settings = new DbSubscriberSettings { Code = "x-fail", FailOn = call => call == 2 };
        var dispatcher = Host(new RecordingTransport(), configure: s =>
        {
            s.AddScoped(_ => fixture.CreateTestDb());
            s.AddSingleton(settings);
            s.AddScoped<IEventSubscriber, DbSubscriber>();
        });
        var rows = await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);

        var sent = await CatalogSentAsync();
        sent[rows[0].Id].Should().NotBeNull("wcześniejsza wiadomość zachowuje SentAt");
        sent[rows[1].Id].Should().BeNull();
        var codes = await ExperienceCodesAsync();
        codes.Should().Contain("x-fail-1").And.NotContain("x-fail-2");
    }

    [Fact]
    public async Task Subscriber_saving_its_own_change_persists_it_independently_of_the_batch()
    {
        var settings = new DbSubscriberSettings { Code = "x-ok" };
        var dispatcher = Host(new RecordingTransport(), configure: s =>
        {
            s.AddScoped(_ => fixture.CreateTestDb());
            s.AddSingleton(settings);
            s.AddScoped<IEventSubscriber, DbSubscriber>();
        });
        await SeedCatalogAsync(Row(Event(), T0.AddMinutes(1)), Row(Event(), T0.AddMinutes(2)));

        (await dispatcher.DispatchOnceAsync(Ct)).Should().Be(2);

        (await ExperienceCodesAsync()).Should().Contain(["x-ok-1", "x-ok-2"]);
        (await CatalogSentAsync()).Values.Should().OnlyContain(v => v != null);
    }

    private Task<string[]> ExperienceCodesAsync()
        => fixture.WithTestDbAsync(async db => await db.Experiences.Select(e => e.Code).ToArrayAsync(Ct));

    [Fact]
    public async Task Background_loop_delivers_without_explicit_calls_and_stops_promptly()
    {
        // Pierwsza wiadomość: pętla tła dostarcza ją sama (sygnał z transportu, bez odpytywania zegara). Druga wiadomość
        // zatrzymuje się w transporcie aż do anulowania; limit dostarczenia jest długi, więc anulować może tylko
        // zatrzymanie hosta — transport, który to zobaczy, dowodzi, że pętla kończy się od razu, a nie po limicie.
        var transport = new RecordingTransport();
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var row = (await SeedCatalogAsync(Row(Event(), T0)))[0];
        Guid? held = null; // ustawiany przed zapisem drugiej wiadomości
        transport.OnPublish = async (id, _, ct) =>
        {
            if (id != held)
                return;
            waiting.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            catch (OperationCanceledException)
            {
                cancelled.TrySetResult();
                throw;
            }
        };
        transport.OnPublished = id =>
        {
            if (id == row.Id)
                delivered.TrySetResult();
        };
        // Limit zatrzymania hosta dłuższy niż oczekiwanie na DisposeAsync: pętla, która nie kończy się sama po anulowaniu,
        // nie zostanie porzucona przez host w czasie testu, więc oczekiwanie na zwolnienie hosta się nie powiedzie.
        var host = fixture.WithServices(s =>
            {
                s.AddSingleton<IEventTransport>(transport);
                s.Configure<Microsoft.Extensions.Hosting.HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromMinutes(5));
            })
            .WithWebHostBuilder(b => b.UseSetting("Outbox:Enabled", "true").UseSetting("Outbox:PollInterval", "00:00:00.050")
                .UseSetting("Outbox:DeliveryTimeout", "00:05:00"));
        _hosts.Add(host); // zwalniany także przy błędzie asercji
        _ = host.Services;

        await delivered.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
        transport.Published.Should().Equal(row.Id);

        var second = Row(Event(), T0.AddSeconds(1));
        held = second.Id;
        await SeedCatalogAsync(second);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(60), Ct);
        // Anulować mogło tylko zatrzymanie hosta: limit dostarczenia (5 min) jest dłuższy niż to oczekiwanie.
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct);
        (await CatalogSentAsync())[row.Id].Should().NotBeNull();
    }

    [Fact]
    public async Task Background_loop_does_not_run_when_disabled_in_the_fixture_host()
    {
        var transport = new RecordingTransport();
        var host = fixture.WithServices(s => s.AddSingleton<IEventTransport>(transport));
        _hosts.Add(host);
        await SeedCatalogAsync(Row(Event(), T0));

        host.Services.GetRequiredService<IOptions<OutboxOptions>>().Value.Enabled.Should().BeFalse();
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);

        transport.Published.Should().BeEmpty();
    }

    [Fact]
    public void Options_default_to_enabled_batch_100_and_two_seconds()
    {
        var options = new OutboxOptions();
        options.Enabled.Should().BeTrue();
        options.BatchSize.Should().Be(100);
        options.PollInterval.Should().Be(TimeSpan.FromSeconds(2));
        options.DeliveryTimeout.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Options_bind_from_the_Outbox_section()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Outbox:Enabled"] = "false",
            ["Outbox:BatchSize"] = "7",
            ["Outbox:PollInterval"] = "00:00:05",
        }).Build();
        using var services = new ServiceCollection().AddLogging().AddOutbox(configuration).BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<OutboxOptions>>().Value;
        options.Enabled.Should().BeFalse();
        options.BatchSize.Should().Be(7);
        options.PollInterval.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Default_transport_is_the_null_transport()
    {
        await using var host = fixture.WithServices(_ => { });
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IEventTransport>().Should().BeOfType<NullEventTransport>();
    }

    [Fact]
    public async Task Null_transport_accepts_messages_and_does_nothing()
    {
        await new NullEventTransport(Microsoft.Extensions.Logging.Abstractions.NullLogger<NullEventTransport>.Instance)
            .PublishAsync(Guid.NewGuid(), Event(), Ct);
    }

    [Fact]
    public async Task Unsupported_transport_is_rejected_at_startup_with_a_clear_error()
    {
        await using var host = fixture.WithServices(_ => { }).WithWebHostBuilder(b => b.UseSetting("Events:Transport", "kafka"));

        var act = () => host.Services;

        act.Should().Throw<Exception>().Which.ToString().Should().Contain("Events:Transport").And.Contain("kafka");
    }

    [Theory]
    [InlineData(0, 2, 2)]
    [InlineData(0, 120, 120)]
    [InlineData(1, 2, 4)]
    [InlineData(2, 2, 8)]
    [InlineData(5, 2, 60)]
    [InlineData(40, 2, 60)]
    [InlineData(1000, 2, 60)]
    [InlineData(3, 30, 60)]
    public void Backoff_doubles_the_poll_interval_per_failing_cycle_up_to_sixty_seconds(int failures, int pollSeconds, int expectedSeconds)
        => OutboxBackoff.Delay(TimeSpan.FromSeconds(pollSeconds), failures).Should().Be(TimeSpan.FromSeconds(expectedSeconds));
}
