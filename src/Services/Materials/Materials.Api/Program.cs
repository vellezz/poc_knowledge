using Materials.Api.Auth;
using Materials.Api.Controllers;
using Materials.Api.Health;
using Materials.Api.Http;
using Materials.Application;
using Materials.Infrastructure;
using Materials.Infrastructure.Persistence.Catalog;
using Materials.Infrastructure.Persistence.Library;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();
builder.Services.AddApiProblems();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // ofiara zakleszczenia z dowolnego endpointu: 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

// Kontrolery MVC z jednym kontraktem błędu: błąd wiązania żądania (np. nieczytelny JSON) to 400 bad_request.
builder.Services.AddApiControllers();
builder.Services.AddMaterialsOpenApi(); // jeden dokument v1, generowany przy budowaniu do openapi/Materials.Api.json

// Bazy obu kontekstów, moduły, port Aktywności nad Katalogiem, outbox, transport (Events:Transport = none|rabbitmq), wyszukiwanie.
builder.Services.AddMaterialsInfrastructure(builder.Configuration);

// Handlery komend i zapytań: komendy w warstwie aplikacji, zapytania (strona odczytu) w infrastrukturze.
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
    typeof(MaterialsApplication).Assembly, typeof(InfrastructureServiceCollectionExtensions).Assembly));

// /health/ready: tylko SQL Server (baza obu kontekstów). Raport /health dodaje Meilisearch (AddSearch) i RabbitMQ (AddMessaging).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<CatalogDbContext>("sqlserver-catalog", tags: [HealthTags.Ready])
    .AddDbContextCheck<ActivityDbContext>("sqlserver-activity", tags: [HealthTags.Ready]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx (401/403 z autoryzacji, 404 z routingu, 415 z wiązania) dostaje problem+json

app.UseAuthentication();
app.UseAuthorization();
app.UseBodySizeLimits();

app.MapMaterialsHealth();
app.MapControllers();

app.Run();

public partial class Program;
