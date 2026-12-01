using Materials.Activity.Application.Ports;
using Materials.Activity.Infrastructure;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Catalog.Api;
using Materials.Catalog.Infrastructure;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Search;
using Materials.ContextMap;
using Materials.Shared.Auth;
using Materials.Shared.Health;
using Materials.Shared.Http;
using Materials.Shared.Messaging;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();
builder.Services.AddApiProblems();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // ofiara zakleszczenia z dowolnego endpointu: 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

// Kontrolery MVC z jednym kontraktem błędu: błąd wiązania żądania (np. nieczytelny JSON) to 400 bad_request.
builder.Services.AddApiControllers();
builder.Services.AddMaterialsOpenApi(); // jeden dokument v1, generowany przy budowaniu do openapi/Materials.json

builder.Services.AddDbContext<CatalogDbContext>((sp, options) =>
    CatalogDbContext.Configure(options, ConnectionString(sp)));
builder.Services.AddDbContext<ActivityDbContext>((sp, options) =>
    ActivityDbContext.Configure(options, ConnectionString(sp)));
builder.Services.AddCatalogWriteModel();

builder.Services.AddCatalogModule();
builder.Services.AddActivityModule();
builder.Services.AddScoped<ICatalogFacts, CatalogFacts>(); // port Aktywności nad danymi Katalogu
builder.Services.AddOutbox(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration, ActivityModule.MessagingConsumers); // Events:Transport = none|rabbitmq
builder.Services.AddSearch(builder.Configuration);

// Handlery obu kontekstów i ContextMap są w jednym zestawie serwisu.
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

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

static string ConnectionString(IServiceProvider sp)
    => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
       ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");

public partial class Program;
