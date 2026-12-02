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

    private WebApplicationFactory<WorkerProgram>? _worker;

    public MaterialsAppFixture App { get; } = new();

    public QuizProbe Quizzes { get; } = new();

    public SearchProbe Search { get; } = new();

    public WebApplicationFactory<WorkerProgram> Worker => _worker ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await App.InitializeAsync();
        _worker = new WebApplicationFactory<WorkerProgram>().WithWebHostBuilder(builder =>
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

    public async ValueTask DisposeAsync()
    {
        if (_worker is not null)
            await _worker.DisposeAsync();
        await App.DisposeAsync();
    }
}

[CollectionDefinition("messaging")]
public sealed class MessagingCollection : ICollectionFixture<MessagingFixture>;
