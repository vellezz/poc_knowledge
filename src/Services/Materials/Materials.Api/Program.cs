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
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddApiProblems();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // ofiara zakleszczenia z dowolnego endpointu: 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

builder.Services.AddApiControllers();
builder.Services.AddMaterialsOpenApi(); // jeden dokument v1, generowany przy budowaniu do openapi/Materials.Api.json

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
