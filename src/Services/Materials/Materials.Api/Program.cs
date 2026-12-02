using Materials.Api.Auth;
using Materials.Api.Controllers;
using Materials.Api.Health;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();
builder.Services.AddHttpContextAccessor();
// Użytkownik przypadków użycia: wyłącznie sub i zakresy tokenu żądania (tożsamość systemowa jest tylko w Workerze).
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddApiProblems();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // ofiara zakleszczenia z dowolnego endpointu: 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

// Kontrolery MVC z jednym kontraktem błędu: błąd wiązania żądania (np. nieczytelny JSON) to 400 bad_request.
builder.Services.AddApiControllers();
builder.Services.AddMaterialsOpenApi(); // jeden dokument v1, generowany przy budowaniu do openapi/Materials.Api.json

// Przypadki użycia i potok; model zapisu i odczytu, zapytania, wyszukiwanie, sprawdzenia zdrowia. Zdarzenia integracyjne
// Api tylko zapisuje do outboxa (w transakcji zmiany) — na brokera wysyła je Materials.Worker.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, OutboxDelivery.Disabled);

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
