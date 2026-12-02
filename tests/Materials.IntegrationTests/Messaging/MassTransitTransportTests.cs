using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using MassTransit;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Messaging.Library;
using Materials.Contracts;
using Materials.Api.Health;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Transport zdarzeń na MassTransit/RabbitMQ (R5, D2, D17): outbox → exchange kontraktu z <c>MessageId</c> = id wiersza,
/// broker niedostępny (wiadomość czeka w outboxie), konsument <c>QuizCompleted</c> (idempotencja, wadliwe wiadomości,
/// ponowienia, kolejka <c>_error</c>), wybór transportu i sprawdzenia zdrowia.
/// </summary>
[Collection("messaging")]
public class MassTransitTransportTests(MessagingFixture fixture) : IAsyncLifetime
{
    private static readonly TimeSpan Patience = MessagingFixture.Patience;
    private static readonly string QuizExchange = MessagingTopology.ExchangeFor(typeof(QuizCompleted));
    private static readonly string ErrorQueue = QuizCompletedConsumer.QueueName + MessagingTopology.ErrorQueueSuffix;

    public async ValueTask InitializeAsync()
    {
        fixture.Quizzes.Fail = null;
        await fixture.App.ResetAsync();
    }

    public ValueTask DisposeAsync()
    {
        fixture.Quizzes.Fail = null;
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_state_change_reaches_the_contract_exchange_with_the_outbox_row_id_as_MessageId()
    {
        var content = await SeedContentAsync(fixture.App, "dostarczenie");
        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), "Materials.Contracts:ContentOpened");
        using var user = fixture.App.User("user-1");

        await user.PostAsync(Opened(content, T0));
        var row = await OutboxRowAsync(nameof(ContentOpened));
        (await fixture.Dispatcher.DispatchOnceAsync(Ct)).Should().Be(1);

        var received = await probe.NextAsync(Patience);
        received.MessageId.Should().Be(row.Id);
        received.MessageType.Should().Contain("urn:message:Materials.Contracts:ContentOpened");
        var payload = JsonDocument.Parse(row.Payload).RootElement;
        foreach (var field in new[] { "eventId", "userId", "contentId", "versionId", "language" })
            received.Message.GetProperty(field).GetString().Should().Be(payload.GetProperty(field).GetString(), field);
        received.Message.GetProperty("occurredAt").GetDateTimeOffset().Should().Be(payload.GetProperty("occurredAt").GetDateTimeOffset());
        (await OutboxRowAsync(nameof(ContentOpened))).SentAt.Should().NotBeNull();
    }

    [Fact]
    public async Task While_the_broker_is_down_the_message_stays_in_the_outbox_and_leaves_after_it_returns()
    {
        var content = await SeedContentAsync(fixture.App, "broker");
        using var user = fixture.App.User("user-1");

        await fixture.StopBrokerAsync();
        try
        {
            // Żądanie HTTP, które zapisuje zdarzenie, nie zależy od brokera.
            await user.PostAsync(Opened(content, T0));
            var row = await OutboxRowAsync(nameof(ContentOpened));

            var clock = Stopwatch.StartNew();
            (await fixture.Dispatcher.DispatchOnceAsync(Ct)).Should().Be(0);
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(25), "publikacja ma limit czasu (RabbitMq:PublishTimeout)");
            (await OutboxRowAsync(nameof(ContentOpened))).SentAt.Should().BeNull();
            row.SentAt.Should().BeNull();
        }
        finally
        {
            await fixture.StartBrokerAsync();
        }

        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), "Materials.Contracts:ContentOpened");
        var id = (await OutboxRowAsync(nameof(ContentOpened))).Id;
        await Eventually.ThatAsync(async () => await fixture.Dispatcher.DispatchOnceAsync(Ct) > 0
                                               || (await OutboxRowAsync(nameof(ContentOpened))).SentAt is not null,
            Patience, "wiadomość z outboxa wysłana po powrocie brokera");

        (await OutboxRowAsync(nameof(ContentOpened))).SentAt.Should().NotBeNull();
        (await probe.NextAsync(Patience)).MessageId.Should().Be(id);
    }

    [Fact]
    public async Task A_QuizCompleted_from_another_service_completes_the_content_exactly_once_however_often_it_arrives()
    {
        var quiz = Guid.NewGuid();
        var content = await SeedRuleAsync(fixture.App, "quiz", percent: null, minSec: null, quizzes: [quiz]);
        using var user = fixture.App.User("user-1");
        await user.PostAsync(Opened(content, T0));

        // Bez pól opcjonalnych; ta sama wiadomość dwa razy, potem to samo zaliczenie z innym EventId.
        var first = QuizMessage(Guid.NewGuid(), "user-1", quiz, T0.AddMinutes(1));
        await PublishQuizAsync(first);
        await PublishQuizAsync(first);
        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-1", quiz, T0.AddMinutes(2)));
        await fixture.Quizzes.WaitForAsync(quiz, 3, Patience);

        (await StateAsync(fixture.App, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await OutboxOfAsync(fixture.App, nameof(ContentCompleted), "user-1")).Should().ContainSingle();
        var completions = await QuizzesAsync(fixture.App, "user-1");
        completions.Should().ContainSingle().Which.CompletedAt.Should().Be(T0.AddMinutes(1), "najwcześniejsze zaliczenie zostaje");
    }

    [Fact]
    public async Task Malformed_messages_go_to_the_error_queue_without_retries_and_the_consumer_keeps_working()
    {
        var invalidQuiz = Guid.NewGuid();
        var validQuiz = Guid.NewGuid();
        var before = await ErrorDepthAsync();

        await BrokerProbe.PublishRawAsync(fixture.BrokerConnection(), QuizExchange, "{nie json"u8.ToArray(), "application/vnd.masstransit+json");
        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "", invalidQuiz, T0));
        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-2", validQuiz, T0));

        await fixture.Quizzes.WaitForAsync(validQuiz, 1, Patience);
        await Eventually.ThatAsync(async () => await ErrorDepthAsync() >= before + 2, Patience, "dwie wiadomości w kolejce _error");

        (await ErrorDepthAsync()).Should().Be(before + 2);
        fixture.Quizzes.Finished(invalidQuiz).Should().Be(1, "wiadomość wadliwa nie jest ponawiana");
        (await QuizzesAsync(fixture.App, "user-2")).Should().ContainSingle().Which.QuizId.Should().Be(validQuiz);
    }

    [Fact]
    public async Task A_technical_failure_is_retried_as_configured_and_then_goes_to_the_error_queue()
    {
        var failing = Guid.NewGuid();
        var afterwards = Guid.NewGuid();
        var before = await ErrorDepthAsync();
        fixture.Quizzes.Fail = r => r.QuizId == failing;

        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-3", failing, T0));
        await Eventually.ThatAsync(async () => await ErrorDepthAsync() >= before + 1, Patience, "wiadomość w kolejce _error");

        fixture.Quizzes.Finished(failing).Should().Be(1 + MessagingFixture.RetryLimit);
        (await ErrorDepthAsync()).Should().Be(before + 1);

        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-3", afterwards, T0));
        await fixture.Quizzes.WaitForAsync(afterwards, 1, Patience);
        (await QuizzesAsync(fixture.App, "user-3")).Should().ContainSingle().Which.QuizId.Should().Be(afterwards);
    }

    [Fact]
    public async Task A_stopped_broker_shows_in_the_monitoring_report_but_not_in_readiness_or_liveness()
    {
        (await fixture.HealthStatusAsync(HealthEndpoints.All)).Should().Be(HttpStatusCode.OK);
        (await HealthReportAsync(HealthEndpoints.All)).Should().ContainKey(MessagingModule.HealthCheckName);

        await fixture.StopBrokerAsync();
        try
        {
            await Eventually.ThatAsync(async () => await fixture.HealthStatusAsync(HealthEndpoints.All) == HttpStatusCode.ServiceUnavailable,
                Patience, "/health zgłasza niedostępny broker");
            (await HealthReportAsync(HealthEndpoints.All))[MessagingModule.HealthCheckName].Should().NotBe("Healthy");
            (await fixture.HealthStatusAsync(HealthEndpoints.Ready)).Should().Be(HttpStatusCode.OK, "HTTP działa bez brokera");
            (await HealthReportAsync(HealthEndpoints.Ready)).Keys.Should().BeEquivalentTo("sqlserver");
            (await fixture.HealthStatusAsync(HealthEndpoints.Live)).Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            await fixture.StartBrokerAsync();
        }

        (await fixture.HealthStatusAsync(HealthEndpoints.All)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_publish_completes_only_after_the_broker_answers_so_a_frozen_broker_leaves_the_row_unsent()
    {
        var content = await SeedContentAsync(fixture.App, "wstrzymany");
        using var user = fixture.App.User("user-1");

        await fixture.PauseBrokerAsync();
        try
        {
            await user.PostAsync(Opened(content, T0));

            var clock = Stopwatch.StartNew();
            (await fixture.Dispatcher.DispatchOnceAsync(Ct)).Should().Be(0, "bez potwierdzenia brokera publikacja się nie kończy");
            clock.Elapsed.Should().BeGreaterThanOrEqualTo(MessagingFixture.PublishTimeout - TimeSpan.FromMilliseconds(200))
                .And.BeLessThan(TimeSpan.FromSeconds(25));
            (await OutboxRowAsync(nameof(ContentOpened))).SentAt.Should().BeNull();
        }
        finally
        {
            await fixture.UnpauseBrokerAsync();
        }

        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), "Materials.Contracts:ContentOpened");
        var id = (await OutboxRowAsync(nameof(ContentOpened))).Id;
        await Eventually.ThatAsync(async () => await fixture.Dispatcher.DispatchOnceAsync(Ct) > 0
                                               || (await OutboxRowAsync(nameof(ContentOpened))).SentAt is not null,
            Patience, "wiadomość wysłana po wznowieniu brokera");
        (await probe.NextAsync(Patience)).MessageId.Should().Be(id, "każda kopia (także spóźniona) ma MessageId wiersza");
    }

    [Fact]
    public async Task A_publish_completes_only_once_delivered_whether_the_bus_is_not_yet_started_or_already_stopped()
    {
        await using var services = new ServiceCollection().AddLogging()
            .AddMessaging(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Events:Transport"] = "rabbitmq", ["RabbitMq:Host"] = fixture.BrokerHost,
                ["RabbitMq:Port"] = fixture.BrokerConnection().Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["RabbitMq:Username"] = MessagingFixture.BrokerUser, ["RabbitMq:Password"] = MessagingFixture.BrokerPassword,
                ["RabbitMq:PublishTimeout"] = MessagingFixture.PublishTimeout.ToString(),
            }).Build(), [])
            .BuildServiceProvider();
        var transport = services.GetRequiredService<IEventTransport>();
        var bus = services.GetRequiredService<IBusControl>();
        await using var probe = await BrokerProbe.BindAsync(fixture.BrokerConnection(), "Materials.Contracts:FavoriteAdded");
        var message = new FavoriteAdded(Guid.NewGuid(), T0, "user-1", Guid.NewGuid());

        // Przed startem magistrali MassTransit otwiera połączenie na żądanie: publikacja kończy się dopiero po potwierdzeniu,
        // więc wiersz oznaczony jako wysłany naprawdę jest u brokera.
        var beforeStartId = Guid.NewGuid();
        await transport.PublishAsync(beforeStartId, message, Ct);
        (await probe.NextAsync(Patience)).MessageId.Should().Be(beforeStartId);

        await bus.StartAsync(Ct);
        await bus.StopAsync(Ct);
        // Po zatrzymaniu magistrali tak samo: publikacja nie udaje sukcesu — kończy się po potwierdzeniu i wiadomość jest u brokera.
        var afterStopId = Guid.NewGuid();
        await transport.PublishAsync(afterStopId, message, Ct);
        (await probe.NextAsync(Patience)).MessageId.Should().Be(afterStopId);
    }

    [Fact]
    public async Task Duplicates_handled_in_parallel_still_complete_the_content_once()
    {
        var quiz = Guid.NewGuid();
        var content = await SeedRuleAsync(fixture.App, "rownolegle", percent: null, minSec: null, quizzes: [quiz]);
        using var user = fixture.App.User("user-4");
        await user.PostAsync(Opened(content, T0));
        var gate = fixture.Quizzes.GateFor(quiz, 4);

        var same = QuizMessage(Guid.NewGuid(), "user-4", quiz, T0.AddMinutes(1));
        await PublishQuizAsync(same);
        await PublishQuizAsync(same);
        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-4", quiz, T0.AddMinutes(2)));
        await PublishQuizAsync(QuizMessage(Guid.NewGuid(), "user-4", quiz, T0.AddMinutes(3)));
        await fixture.Quizzes.WaitForAsync(quiz, 4, Patience);

        gate.Opened.Should().BeTrue("cztery komendy były w handlerze jednocześnie");
        (await StateAsync(fixture.App, "user-4", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await OutboxOfAsync(fixture.App, nameof(ContentCompleted), "user-4")).Should().ContainSingle();
        (await QuizzesAsync(fixture.App, "user-4")).Should().ContainSingle().Which.CompletedAt.Should().Be(T0.AddMinutes(1));
    }

    [Fact]
    public async Task A_message_without_event_id_or_completion_time_goes_to_the_error_queue_without_retries()
    {
        var noEventId = Guid.NewGuid();
        var noTime = Guid.NewGuid();
        var before = await ErrorDepthAsync();

        await PublishQuizAsync(new { completedAt = T0, userId = "user-5", quizId = noEventId });
        await PublishQuizAsync(new { eventId = Guid.NewGuid(), userId = "user-5", quizId = noTime });
        await Eventually.ThatAsync(async () => await ErrorDepthAsync() >= before + 2, Patience, "dwie wiadomości w kolejce _error");

        (await ErrorDepthAsync()).Should().Be(before + 2);
        fixture.Quizzes.Finished(noEventId).Should().Be(1);
        fixture.Quizzes.Finished(noTime).Should().Be(1);
        (await QuizzesAsync(fixture.App, "user-5")).Should().BeEmpty("czas 0001-01-01 nie może zostać najwcześniejszym zaliczeniem");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task The_command_rejects_a_default_event_id_or_completion_time(bool withEventId, bool withTime)
    {
        await using var scope = fixture.App.CreateScope();
        var command = new Materials.Application.Library.Features.Completion.RecordQuizCompletion(
            "user-6", Guid.NewGuid(), withTime ? T0 : default, withEventId ? Guid.NewGuid() : Guid.Empty);

        scope.ServiceProvider.GetRequiredService<Materials.Application.BuildingBlocks.Security.ProcessingIdentity>().UseSystemIdentity();
        var result = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(command, Ct);

        result.Failure!.Code.Should().Be("invalid_message");
        (await QuizzesAsync(fixture.App, "user-6")).Should().BeEmpty();
    }

    [Fact]
    public async Task Transport_none_registers_no_bus_and_the_null_transport()
    {
        var services = fixture.App.Service<IServiceProvider>();

        services.GetService<IBus>().Should().BeNull();
        services.GetService<IBusControl>().Should().BeNull();
        services.GetServices<IHostedService>().Select(s => s.GetType().Namespace ?? string.Empty)
            .Should().NotContain(ns => ns.StartsWith("MassTransit", StringComparison.Ordinal));
        await using var scope = fixture.App.CreateScope();
        scope.ServiceProvider.GetRequiredService<IEventTransport>().Should().BeOfType<NullEventTransport>();
    }

    [Fact]
    public async Task Transport_rabbitmq_publishes_through_masstransit()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IEventTransport>().Should().BeOfType<MassTransitEventTransport>();
        scope.ServiceProvider.GetService<IBus>().Should().NotBeNull();
    }

    [Fact]
    public async Task Rabbitmq_without_a_host_stops_the_start_with_a_clear_error()
    {
        await using var host = fixture.App.WithSetting("Events:Transport", "rabbitmq");

        var act = () => host.Services;

        act.Should().Throw<Exception>().Which.ToString().Should().Contain("RabbitMq:Host").And.Contain("rabbitmq");
    }

    private static QuizCompleted QuizMessage(Guid eventId, string userId, Guid quizId, DateTimeOffset at) => new(eventId, at, userId, quizId);

    private async Task<Dictionary<string, string>> HealthReportAsync(string path)
    {
        using var client = fixture.Host.CreateClient();
        using var response = await client.GetAsync(path, Ct);
        var report = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        return report.GetProperty("checks").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetString()!);
    }

    /// <summary>Publikacja jak z serwisu testów: koperta MassTransit na exchange kontraktu po jego nazwie (treść dowolna, także niepełna).</summary>
    private Task PublishQuizAsync(object message)
    {
        var envelope = new
        {
            messageId = Guid.NewGuid(),
            messageType = new[] { "urn:message:Materials.Contracts:QuizCompleted" },
            message,
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonSerializerOptions.Web));
        return BrokerProbe.PublishRawAsync(fixture.BrokerConnection(), QuizExchange, body, "application/vnd.masstransit+json");
    }

    private Task<uint> ErrorDepthAsync() => BrokerProbe.QueueDepthAsync(fixture.BrokerConnection(), ErrorQueue);

    private Task<OutboxMessage> OutboxRowAsync(string type)
        => fixture.App.WithWriteModelAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Type == type, Ct));
}
