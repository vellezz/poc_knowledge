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
    // Oba typy zdarzeń materiału na jednej kolejce indeksowania (jeden aktywny konsument, po jednej wiadomości, długie
    // ponowienia i kill switch przy niedostępnym silniku — MessagingModule.SearchIndexQueue).
    bus.AddConsumer<ContentPublishedConsumer>().Endpoint(e => e.Name = MessagingModule.SearchIndexQueue);
    bus.AddConsumer<ContentWithdrawnConsumer>().Endpoint(e => e.Name = MessagingModule.SearchIndexQueue);
});

var app = builder.Build();

// Same probe paths as the Api; the Worker has no authentication or rate limiting to exclude them from.
app.MapHealthChecks(HealthTags.LivePath, new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(HealthTags.ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Ready) });
app.MapHealthChecks(HealthTags.StartupPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Startup) });
app.MapHealthChecks(HealthTags.ReportPath);

app.Run();

/// <summary>
/// Punkt wejścia <c>materials-worker</c>: dostarcza outbox serwisu na RabbitMQ (<see cref="OutboxDelivery.Enabled"/>) i hostuje
/// konsumentów z <c>Consumers/</c> (z inboxem). Wystawia tylko sondy: <c>/health/live</c>, <c>/health/ready</c> (SQL Server
/// i magistrala), <c>/health/startup</c> (migracje) i <c>/health</c> (także Meilisearch). Klasa jawna, żeby testy mogły
/// uruchomić proces.
/// </summary>
public partial class Program;
