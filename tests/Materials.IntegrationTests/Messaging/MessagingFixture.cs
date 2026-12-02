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

/// <summary>
/// Kolekcja „messaging”: pełny przepływ zdarzeń na kontenerach — własna aplikacja testowa (<see cref="App"/>: Api na SQL
/// Server, Meilisearch i RabbitMQ) i <see cref="Worker"/> na tych samych kontenerach (dostarczanie outboxa, konsumenci z
/// inboxem). Worker ma sondy w potoku komend konsumentów i krótki limit żądań do Meilisearch (szybkie ponowienia w testach).
/// </summary>
public sealed class MessagingFixture : IAsyncLifetime
{
    /// <summary>Hojny limit oczekiwania na zdarzenie asynchroniczne (dostarczenie, zmiana stanu brokera).</summary>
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
                services.AddSingleton<IPipelineBehavior<RecordQuizCompletion, Result>>(Quizzes);
                services.AddSingleton<IPipelineBehavior<RefreshSearchDocument, Result>>(Search);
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
