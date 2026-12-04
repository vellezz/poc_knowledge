using System.Net;
using System.Text;
using System.Text.Json;
using Materials.Contracts;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;
using static Materials.IntegrationTests.Reader.ReaderApi;
using static Materials.IntegrationTests.Search.SearchApi;
using InboxRow = MassTransit.EntityFrameworkCoreIntegration.InboxState;

namespace Materials.IntegrationTests.Messaging;

[Collection("messaging")]
public class WorkerMessagingTests(MessagingFixture fixture) : IAsyncLifetime
{
    private static readonly TimeSpan Patience = MessagingFixture.Patience;
    private const string QuizExchange = "Materials.Contracts:QuizCompleted";
    private const string QuizErrorQueue = "materials-quiz-completed_error";
    private const string PublishedQueue = "materials-content-published";
    private const string PublishedErrorQueue = "materials-content-published_error";
    private const string WithdrawnQueue = "materials-content-withdrawn";

    private readonly HttpClient _operator = fixture.App.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.App.Reader();

    public async ValueTask InitializeAsync()
    {
        fixture.Quizzes.Fail = null;
        await Eventually.ThatAsync(async () => await fixture.App.OutboxCountAsync() == 0
                                               && await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), PublishedQueue) == 0
                                               && await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), WithdrawnQueue) == 0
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
    public async Task A_course_publication_and_withdrawal_reach_the_search_index_through_the_worker()
    {
        var lesson = await PublishedContentAsync(_operator, "lekcja");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, "kurs");
        await SaveCourseOkAsync(_operator, versionId, rowVersion, CourseCommand("Kurs o melatoninie", Module("Moduł", lesson)) with { Experiences = ["mental"] });

        await CourseThroughAsync(_operator, versionId);
        await Eventually.ThatAsync(async () => (await _reader.SearchSlugsAsync("melatoninie")).SequenceEqual(["kurs"]), Patience, "kurs w indeksie");

        await CourseTransitionOkAsync(_operator, versionId, "withdrawn");
        await Eventually.ThatAsync(async () => (await _reader.SearchSlugsAsync("melatoninie")).Count == 0, Patience, "kurs usunięty z indeksu");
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
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), PublishedErrorQueue);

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
        await fixture.Search.WaitForAsync(contentId, fixture.Search.Failures(contentId) + 1, Patience);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);
        await probe.Invoking(p => p.NextAsync(TimeSpan.FromSeconds(3))).Should().ThrowAsync<TimeoutException>("ponowienia konsumenta nie publikują zdarzenia drugi raz");
        (await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), PublishedErrorQueue)).Should().Be(errorsBefore);
        fixture.Search.Attempts(contentId).Should().Be(fixture.Search.Failures(contentId) + 1);
    }

    [Fact]
    public async Task With_meilisearch_down_the_api_write_succeeds_and_exhausted_retries_end_in_the_error_queue()
    {
        var errorQueue = PublishedErrorQueue;
        var errorsBefore = await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), errorQueue);

        await fixture.App.PauseSearchEngineAsync();
        try
        {
            var (contentId, _) = await PublishAsync(_operator, "sen", Body("Melatonina", "Treść."));

            await Eventually.ThatAsync(async () => await BrokerProbe.QueueDepthAsync(fixture.App.BrokerConnection(), errorQueue) > errorsBefore,
                Patience, "wiadomość w kolejce _error po wyczerpaniu ponowień");
            fixture.Search.Failures(contentId).Should().Be(5, "próba i cztery ponowienia (100 ms, 500 ms, 1 s, 5 s)");
        }
        finally
        {
            await fixture.App.UnpauseSearchEngineAsync();
        }
    }

    [Fact]
    public async Task A_duplicate_QuizCompleted_completes_the_content_once_and_announces_it_once()
    {
        var quiz = Guid.NewGuid();
        var content = await SeedRuleAsync(fixture.App, "quiz", percent: null, minSec: null, quizzes: [quiz]);
        using var user = fixture.App.User("user-1");
        await user.PostAsync(Opened(content, T0));
        await using var completed = await BrokerProbe.BindAsync(fixture.App.BrokerConnection(), "Materials.Contracts:ContentCompleted");

        var messageId = Guid.NewGuid();
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(1), "user-1", quiz), messageId);
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(1), "user-1", quiz), messageId);
        await PublishQuizAsync(new QuizCompleted(Guid.NewGuid(), T0.AddMinutes(2), "user-1", quiz), Guid.NewGuid());
        await fixture.Quizzes.WaitForAsync(quiz, 2, Patience);
        await Eventually.ThatAsync(async () => await ConsumedAsync() == 2, Patience, "dwie różne wiadomości przetworzone przez inbox");

        (await StateAsync(fixture.App, "user-1", content.ContentId)).Status.Should().Be(UserContentStatus.Completed);
        (await completed.NextAsync(Patience)).Message.GetProperty("userId").GetString().Should().Be("user-1");
        await completed.Invoking(p => p.NextAsync(TimeSpan.FromSeconds(3))).Should().ThrowAsync<TimeoutException>("ukończenie ogłaszane raz");
        (await fixture.App.WithTestDbAsync(db => db.Set<InboxRow>().CountAsync(Ct))).Should().Be(2, "duplikat z tym samym MessageId to ten sam wpis inboxa");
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
        await Eventually.ThatAsync(async () => await ConsumedAsync() == 2, Patience, "obie wiadomości zatwierdzone przez inbox"); // the probe answers before the consumer commits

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
    public async Task The_worker_exposes_liveness_and_readiness_covering_the_database_and_the_bus()
    {
        using var client = fixture.Worker.CreateClient();

        (await client.GetAsync("/health", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        var report = await fixture.Worker.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(Ct);
        report.Entries.Select(e => (e.Key, e.Value.Status)).Should().BeEquivalentTo(
        [
            (MaterialsDbContext.HealthCheckName, HealthStatus.Healthy),
            (MessagingModule.BusHealthCheckName, HealthStatus.Healthy),
        ]);
    }

    private Task PublishQuizAsync(object message, Guid messageId)
    {
        var envelope = new { messageId, messageType = new[] { "urn:message:Materials.Contracts:QuizCompleted" }, message };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonSerializerOptions.Web));
        return BrokerProbe.PublishRawAsync(fixture.App.BrokerConnection(), QuizExchange, body, "application/vnd.masstransit+json");
    }

    private Task<int> ConsumedAsync()
        => fixture.App.WithTestDbAsync(db => db.Set<InboxRow>().CountAsync(i => i.Consumed != null, Ct));
}
