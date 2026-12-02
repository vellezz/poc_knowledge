using System.Net;
using System.Text;
using System.Text.Json;
using Materials.Application.BuildingBlocks.Security;
using Materials.Contracts;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Messaging;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;
using static Materials.IntegrationTests.Reader.ReaderApi;
using static Materials.IntegrationTests.Search.SearchApi;
using InboxRow = MassTransit.EntityFrameworkCoreIntegration.InboxState;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Zdarzenia na kontenerach (SQL Server, RabbitMQ, Meilisearch): Api zapisuje outbox w transakcji zmiany, Worker dostarcza go
/// na brokera i konsumuje (indeks wyszukiwania z własnych zdarzeń, <c>QuizCompleted</c> z inboxem). Broker i Meilisearch
/// niedostępne, duplikaty, wiadomości wadliwe i błędy techniczne.
/// </summary>
[Collection("messaging")]
public class WorkerMessagingTests(MessagingFixture fixture) : IAsyncLifetime
{
    private static readonly TimeSpan Patience = MessagingFixture.Patience;
    private static readonly string QuizExchange = MessagingTopology.ExchangeFor(typeof(QuizCompleted));
    private const string QuizErrorQueue = "materials-quiz-completed" + MessagingTopology.ErrorQueueSuffix;
    private const string SearchErrorQueue = MessagingModule.SearchIndexQueue + MessagingTopology.ErrorQueueSuffix;

    private readonly HttpClient _operator = fixture.App.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.App.Reader();

    public async ValueTask InitializeAsync()
    {
        fixture.Quizzes.Fail = null;
        // Worker kończy pracę poprzedniego testu (outbox wysłany, kolejki puste), zanim dane znikną spod niego.
        await Eventually.ThatAsync(async () => await fixture.App.OutboxCountAsync() == 0
                                               && await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), MessagingModule.SearchIndexQueue) == 0
                                               && await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), "materials-quiz-completed") == 0,
            Patience, "Worker bezczynny");
        await fixture.App.ResetAsync();
    }

    public ValueTask DisposeAsync()
    {
        fixture.Quizzes.Fail = null;
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task An_editorial_publish_reaches_the_contract_exchange_and_the_search_index_through_the_worker()
    {
        await using var probe = await BrokerProbe.BindAsync(fixture.App.BrokerConnection(), "Materials.Contracts:ContentPublished");

        var (contentId, versionId) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));

        var received = await probe.NextAsync(Patience);
        received.MessageType.Should().Contain("urn:message:Materials.Contracts:ContentPublished");
        received.Message.GetProperty("contentId").GetGuid().Should().Be(contentId);
        received.Message.GetProperty("versionId").GetGuid().Should().Be(versionId);
        received.Message.GetProperty("language").GetString().Should().Be("pl");
        await Eventually.ThatAsync(async () => (await _reader.SearchSlugsAsync("melatonina")).SequenceEqual(["sen"]), Patience, "materiał w indeksie");
        await Eventually.ThatAsync(async () => await fixture.App.OutboxCountAsync() == 0, Patience, "outbox opróżniony przez Workera");
    }

    [Fact]
    public async Task With_the_broker_down_the_api_write_succeeds_and_the_event_is_delivered_after_the_broker_returns()
    {
        await fixture.App.StopBrokerAsync();
        Guid contentId;
        try
        {
            (contentId, _) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));

            (await fixture.App.OutboxAsync<ContentPublished>()).Should().ContainSingle().Which.ContentId.Should().Be(contentId);
            (await fixture.App.EngineDocumentAsync("pl", contentId)).Should().BeNull();
        }
        finally
        {
            await fixture.App.StartBrokerAsync();
        }

        await MaterialsAppFixture.WaitUntilHealthyAsync(fixture.Worker);

        await fixture.Search.WaitForAsync(contentId, 1, Patience); // próba zapisana przez sondę (po powrocie handlera)
        (await fixture.App.EngineDocumentAsync("pl", contentId)).Should().NotBeNull("zdarzenie dostarczone po powrocie brokera i zaindeksowane");
        await Eventually.ThatAsync(async () => await fixture.App.OutboxCountAsync() == 0, Patience, "outbox opróżniony");
        fixture.Search.Failures(contentId).Should().Be(0, "jedno dostarczenie, bez ponowień");
        fixture.Search.Attempts(contentId).Should().Be(1);
    }

    [Fact]
    public async Task With_meilisearch_down_the_consumer_retries_and_the_event_is_published_once()
    {
        await using var probe = await BrokerProbe.BindAsync(fixture.App.BrokerConnection(), "Materials.Contracts:ContentPublished");
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), SearchErrorQueue);

        await fixture.App.PauseSearchEngineAsync();
        Guid contentId;
        try
        {
            (contentId, _) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));
            (await probe.NextAsync(Patience)).Message.GetProperty("contentId").GetGuid().Should().Be(contentId);
            await Eventually.ThatAsync(() => Task.FromResult(fixture.Search.Failures(contentId) >= 2), Patience, "konsument ponawia przy niedostępnym silniku");
        }
        finally
        {
            await fixture.App.UnpauseSearchEngineAsync();
        }

        await Eventually.ThatAsync(async () => (await _reader.SearchSlugsAsync("melatonina")).SequenceEqual(["sen"]), Patience, "materiał w indeksie po ponowieniu");
        // Udana próba poprzedziła indeksację, więc wszystkie nieudane są już zapisane; czekamy na zapis udanej.
        await fixture.Search.WaitForAsync(contentId, fixture.Search.Failures(contentId) + 1, Patience);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);
        await probe.Invoking(p => p.NextAsync(TimeSpan.FromSeconds(3))).Should().ThrowAsync<TimeoutException>("ponowienia konsumenta nie publikują zdarzenia drugi raz");
        (await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), SearchErrorQueue)).Should().Be(errorsBefore);
        fixture.Search.Attempts(contentId).Should().Be(fixture.Search.Failures(contentId) + 1);
    }

    [Fact]
    public async Task A_meilisearch_outage_longer_than_the_immediate_retries_heals_by_itself_without_the_error_queue()
    {
        await using var probe = await BrokerProbe.BindAsync(fixture.App.BrokerConnection(), "Materials.Contracts:ContentPublished");
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), SearchErrorQueue);

        await fixture.App.PauseSearchEngineAsync();
        Guid contentId;
        try
        {
            (contentId, _) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));
            (await probe.NextAsync(Patience)).Message.GetProperty("contentId").GetGuid().Should().Be(contentId);
            // Dłużej niż ponowienia wzorca (100 ms, 500 ms, 1 s, 5 s): wiadomość nadal czeka na kolejce, nie w _error.
            await Eventually.ThatAsync(() => Task.FromResult(fixture.Search.Failures(contentId) >= 5), Patience, "krótkie ponowienia wyczerpane");
            await Task.Delay(TimeSpan.FromSeconds(10), Ct);
            (await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), SearchErrorQueue)).Should().Be(errorsBefore);
        }
        finally
        {
            await fixture.App.UnpauseSearchEngineAsync();
        }

        await Eventually.ThatAsync(async () => await fixture.App.EngineDocumentAsync("pl", contentId) is not null, Patience,
            "dokument zaindeksowany po powrocie silnika");
        (await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), SearchErrorQueue)).Should().Be(errorsBefore);
        await probe.Invoking(p => p.NextAsync(TimeSpan.FromSeconds(2))).Should().ThrowAsync<TimeoutException>("ponowienia nie publikują drugi raz");
    }

    [Fact]
    public async Task The_search_index_queue_has_a_single_active_consumer_across_workers()
    {
        var output = await fixture.App.BrokerQueuesAsync();
        var queues = output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        queues.Where(q => QueueName(q) == MessagingModule.SearchIndexQueue).Should().ContainSingle(output)
            .Which.Should().Contain("quorum").And.Contain("x-single-active-consumer");
        queues.Where(q => QueueName(q) == "materials-quiz-completed").Should().ContainSingle(output)
            .Which.Should().NotContain("x-single-active-consumer");

        static string QueueName(string line) => line.Split('\t', ' ')[0];
    }

    [Fact]
    public async Task A_duplicate_QuizCompleted_completes_the_content_once_and_announces_it_once()
    {
        var quiz = Guid.NewGuid();
        var content = await SeedRuleAsync(fixture.App, "quiz", percent: null, minSec: null, quizzes: [quiz]);
        using var user = fixture.App.User("user-1");
        await user.PostAsync(Opened(content, T0));
        await using var completed = await BrokerProbe.BindAsync(fixture.App.BrokerConnection(), "Materials.Contracts:ContentCompleted");

        // Ta sama wiadomość dostarczona dwa razy (ten sam MessageId — pomija ją inbox), potem to samo zaliczenie z innym EventId.
        var messageId = Guid.NewGuid();
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(1), "user-1", quiz), messageId);
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(1), "user-1", quiz), messageId);
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(2), "user-1", quiz), Guid.NewGuid());
        await fixture.Quizzes.WaitForAsync(quiz, 2, Patience);
        await Eventually.ThatAsync(async () => await ConsumedAsync() == 2, Patience, "dwie różne wiadomości przetworzone przez inbox");

        (await StateAsync(fixture.App, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await completed.NextAsync(Patience)).Message.GetProperty("userId").GetString().Should().Be("user-1");
        await completed.Invoking(p => p.NextAsync(TimeSpan.FromSeconds(3))).Should().ThrowAsync<TimeoutException>("ukończenie ogłaszane raz");
        (await fixture.App.WithWriteModelAsync(db => db.Set<InboxRow>().CountAsync(Ct))).Should().Be(2, "duplikat z tym samym MessageId to ten sam wpis inboxa");
        (await QuizzesAsync(fixture.App, "user-1")).Should().ContainSingle().Which.CompletedAt.Should().Be(T0.AddMinutes(1), "najwcześniejsze zaliczenie zostaje");
    }

    [Fact]
    public async Task Duplicates_handled_in_parallel_still_complete_the_content_once()
    {
        var quiz = Guid.NewGuid();
        var content = await SeedRuleAsync(fixture.App, "rownolegle", percent: null, minSec: null, quizzes: [quiz]);
        using var user = fixture.App.User("user-4");
        await user.PostAsync(Opened(content, T0));
        var gate = fixture.Quizzes.GateFor(quiz, 3);

        foreach (var minute in new[] { 1, 2, 3 })
            await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(minute), "user-4", quiz), Guid.NewGuid());
        await fixture.Quizzes.WaitForAsync(quiz, 3, Patience);
        // Przegrany wyścig wstawień wycofuje wiadomość, a konsument ją ponawia: czekamy na zatwierdzenie wszystkich trzech.
        await Eventually.ThatAsync(async () => await ConsumedAsync() == 3, Patience, "trzy wiadomości zatwierdzone");

        gate.Opened.Should().BeTrue("trzy komendy były w handlerze jednocześnie");
        (await StateAsync(fixture.App, "user-4", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await QuizzesAsync(fixture.App, "user-4")).Should().ContainSingle().Which.CompletedAt.Should().Be(T0.AddMinutes(1));
    }

    [Fact]
    public async Task A_malformed_QuizCompleted_is_logged_and_acknowledged_and_the_consumer_keeps_working()
    {
        var invalidQuiz = Guid.NewGuid();
        var validQuiz = Guid.NewGuid();
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), QuizErrorQueue);

        await PublishQuizAsync(new { eventId = Guid.NewGuid(), completedAt = T0, userId = "", quizId = invalidQuiz }, Guid.NewGuid());
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0, "user-2", validQuiz), Guid.NewGuid());
        await fixture.Quizzes.WaitForAsync(validQuiz, 1, Patience);
        await fixture.Quizzes.WaitForAsync(invalidQuiz, 1, Patience);

        fixture.Quizzes.Finished(invalidQuiz).Should().Be(1, "porażka komendy nie jest ponawiana");
        (await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), QuizErrorQueue)).Should().Be(errorsBefore);
        (await QuizzesAsync(fixture.App, "user-2")).Should().ContainSingle().Which.QuizId.Should().Be(validQuiz);
    }

    [Fact]
    public async Task A_technical_failure_is_retried_four_times_and_then_goes_to_the_error_queue()
    {
        var failing = Guid.NewGuid();
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), QuizErrorQueue);
        fixture.Quizzes.Fail = r => r.QuizId == failing;

        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0, "user-3", failing), Guid.NewGuid());
        await Eventually.ThatAsync(async () => await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), QuizErrorQueue) > errorsBefore,
            Patience, "wiadomość w kolejce _error");

        fixture.Quizzes.Finished(failing).Should().Be(5, "próba i cztery ponowienia (100 ms, 500 ms, 1 s, 5 s)");
        (await QuizzesAsync(fixture.App, "user-3")).Should().BeEmpty();
    }

    [Fact]
    public async Task The_worker_exposes_liveness_readiness_and_the_monitoring_report()
    {
        using var client = fixture.Worker.CreateClient();

        (await client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/startup", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        await MaterialsAppFixture.WaitUntilHealthyAsync(fixture.Worker); // pełny raport: baza, migracje, Meilisearch, magistrala
    }

    [Fact]
    public async Task Commands_sent_by_worker_consumers_run_as_the_system_identity()
    {
        await using var scope = fixture.Worker.Services.CreateAsyncScope();

        var user = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        user.Should().BeOfType<SystemCurrentUser>();
        (user.IsAuthenticated, user.Subject, user.HasScope("materials.search.reindex")).Should().Be((true, (string?)null, true));
    }

    /// <summary>Publikacja jak z serwisu testów: koperta MassTransit z zadanym <c>MessageId</c> na exchange kontraktu po jego nazwie.</summary>
    private Task PublishQuizAsync(object message, Guid messageId)
    {
        var envelope = new { messageId, messageType = new[] { "urn:message:Materials.Contracts:QuizCompleted" }, message };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonSerializerOptions.Web));
        return BrokerProbe.PublishRawAsync(fixture.App.BrokerConnection(), QuizExchange, body, "application/vnd.masstransit+json");
    }

    /// <summary>Wpisy inboxa przetworzone do końca (zatwierdzone razem z komendą).</summary>
    private Task<int> ConsumedAsync()
        => fixture.App.WithWriteModelAsync(db => db.Set<InboxRow>().CountAsync(i => i.Consumed != null, Ct));
}
