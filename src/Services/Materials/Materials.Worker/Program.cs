using MassTransit;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;
using Materials.Worker.Consumers;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Komendy wysyłane przez konsumentów działają jako system: wszystkie zakresy, bez sub.
builder.Services.AddScoped<ICurrentUser, SystemCurrentUser>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, OutboxDelivery.Enabled, bus =>
{
    bus.AddConsumer<QuizCompletedConsumer>();
    // Indeks wyszukiwania uzgadnia obecny stan materiału, więc dwie wiadomości o materiale nie mogą być przetwarzane naraz
    // (starszy odczyt nadpisałby nowszy): oba typy na jednej kolejce, po jednej wiadomości.
    bus.AddConsumer<ContentPublishedConsumer>().Endpoint(e =>
    {
        e.Name = Program.SearchIndexQueue;
        e.ConcurrentMessageLimit = 1;
    });
    bus.AddConsumer<ContentWithdrawnConsumer>().Endpoint(e =>
    {
        e.Name = Program.SearchIndexQueue;
        e.ConcurrentMessageLimit = 1;
    });
});

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Ready) });
app.MapHealthChecks("/health");

app.Run();

/// <summary>
/// Punkt wejścia <c>materials-worker</c>: dostarcza outbox serwisu na RabbitMQ (<see cref="OutboxDelivery.Enabled"/>) i hostuje
/// konsumentów z <c>Consumers/</c> (z inboxem). Wystawia tylko <c>/health/live</c>, <c>/health/ready</c> (SQL Server) i
/// <c>/health</c> (także RabbitMQ i Meilisearch). Klasa jawna, żeby testy mogły uruchomić proces.
/// </summary>
public partial class Program
{
    /// <summary>Kolejka indeksowania wyszukiwania (<c>ContentPublished</c>, <c>ContentWithdrawn</c>).</summary>
    public const string SearchIndexQueue = "materials-search-index";
}
