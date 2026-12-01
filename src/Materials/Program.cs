using Materials.Activity.Api;
using Materials.Activity.Application.Ports;
using Materials.Activity.Infrastructure;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Catalog.Api;
using Materials.Catalog.Infrastructure;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Search;
using Materials.ContextMap;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();
builder.Services.AddApiProblems();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // ofiara zakleszczenia z dowolnego endpointu: 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

// Błąd wiązania żądania (np. nieczytelny JSON) to 400 bez wyjątku także w środowisku deweloperskim;
// treść problemu dopisuje middleware stron statusu.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

builder.Services.AddDbContext<CatalogDbContext>((sp, options) =>
    CatalogDbContext.Configure(options, ConnectionString(sp)));
builder.Services.AddDbContext<ActivityDbContext>((sp, options) =>
    ActivityDbContext.Configure(options, ConnectionString(sp)));
builder.Services.AddCatalogWriteModel();

builder.Services.AddCatalogModule();
builder.Services.AddActivityModule();
builder.Services.AddScoped<ICatalogFacts, CatalogFacts>(); // port Aktywności nad danymi Katalogu
builder.Services.AddOutbox(builder.Configuration);
builder.Services.AddSearch(builder.Configuration);

// Handlery obu kontekstów i ContextMap są w jednym zestawie serwisu.
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx (401/403 z autoryzacji, 404 z routingu, 400 z wiązania) dostaje problem+json

app.UseAuthentication();
app.UseAuthorization();
app.UseBodySizeLimits();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapAdminContentEndpoints();
app.MapAdminWorkflowEndpoints();
app.MapAdminCourseEndpoints();
app.MapAdminDictionaryEndpoints();
app.MapReaderContentEndpoints();
app.MapReaderCourseEndpoints();
app.MapReferenceEndpoints();
app.MapSearchEndpoints();
app.MapActivityEndpoints();
app.MapMyActivityEndpoints();
app.MapInternalEndpoints();

app.Run();

static string ConnectionString(IServiceProvider sp)
    => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
       ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");

public partial class Program;
