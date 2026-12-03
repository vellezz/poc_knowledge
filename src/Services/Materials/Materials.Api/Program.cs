using Materials.Api.Auth;
using Materials.Api.ExceptionHandlers;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Storage;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // wyczerpane ponowienia EF po błędzie przejściowym (np. zakleszczenie): 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear())
    .AddJsonOptions(options => options.JsonSerializerOptions.RespectRequiredConstructorParameters = true)
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(StatusCodes.Status400BadRequest);
    });
builder.Services.AddOpenApi("v1", options => options.AddOperationTransformer((operation, context, _) =>
{
    if (context.Description.ActionDescriptor is ControllerActionDescriptor action)
    {
        operation.OperationId = $"{action.ControllerName}_{action.ActionName}";
    }

    return Task.CompletedTask;
}));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, OutboxDelivery.Disabled);

var healthChecks = builder.Services.AddHealthChecks()
    .AddDbContextCheck<MaterialsDbContext>(MaterialsDbContext.HealthCheckName);
if (builder.Configuration.GetSection(S3StorageOptions.Section).Exists())
    healthChecks.AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name);

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx (401/403 z autoryzacji, 404 z routingu, 415 z wiązania) dostaje problem+json

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz", new HealthCheckOptions { Predicate = check => check.Name != MessagingModule.BusHealthCheckName }).AllowAnonymous();
if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapControllers();

app.Run();

public partial class Program;
