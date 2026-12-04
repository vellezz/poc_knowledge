extern alias worker;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Domain.BuildingBlocks;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using WorkerProgram = worker::Program;

namespace Materials.IntegrationTests.Messaging;

public sealed class MessagingFixture : IAsyncLifetime
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    private static readonly string[] WorkerQueues =
    [
        "materials-quiz-completed", "materials-content-published", "materials-content-withdrawn",
        "materials-course-published", "materials-course-withdrawn",
    ];

    private WebApplicationFactory<WorkerProgram>? _worker;

    public MaterialsAppFixture App { get; } = new();

    public QuizProbe Quizzes { get; } = new();

    public SearchProbe Search { get; } = new();

    public WebApplicationFactory<WorkerProgram> Worker => _worker ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await App.InitializeAsync();
        _worker = new TestHost<WorkerProgram>().WithWebHostBuilder(builder =>
        {
            App.UseServiceSettings(builder);
            builder.UseSetting("Meilisearch:RequestTimeout", "00:00:01");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IPipelineBehavior<RecordQuizCompletionCommand, Result>>(Quizzes);
                services.AddSingleton<IPipelineBehavior<RefreshSearchDocumentCommand, Result>>(Search);
            });
        });
        await MaterialsAppFixture.WaitUntilHealthyAsync(Worker);
    }

    // A message goes outbox -> queue -> consumer and nothing new enters between tests, so the three are asked in that order:
    // what has left one of them is seen in the next. A delivery stays unacknowledged until its consumer is done, retries included.
    public async Task<bool> WorkerIsIdleAsync()
        => await App.OutboxCountAsync() == 0 && await ReadyAsync() == 0 && await App.UnacknowledgedDeliveriesAsync() == 0;

    private async Task<uint> ReadyAsync()
    {
        var broker = await App.BrokerAsync();
        uint ready = 0;
        foreach (var queue in WorkerQueues)
            ready += await BrokerProbe.QueueDepthAsync(broker, queue);
        return ready;
    }

    public async ValueTask DisposeAsync()
    {
        if (_worker is not null)
            await _worker.DisposeAsync();
        await App.DisposeAsync();
    }
}

[CollectionDefinition("messaging")]
public sealed class MessagingCollection : ICollectionFixture<MessagingFixture>;
