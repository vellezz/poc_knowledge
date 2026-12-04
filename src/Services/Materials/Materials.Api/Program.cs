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
// Every problem carries `code`: the use case or an exception handler sets its own, any other problem gets the code of its status.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
    context.ProblemDetails.Extensions.TryAdd("code", ProblemCode(status));
});
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // wyczerpane ponowienia EF po błędzie przejściowym (np. zakleszczenie): 503 retry_later
builder.Services.AddExceptionHandler<SearchUnavailableExceptionHandler>(); // niedostępny silnik wyszukiwania: 503 search_unavailable

// One rule for what a request must carry:
// - the model binder refuses a request it cannot read (broken JSON, a body without a required member, an unreadable query or route value):
//   400 bad_request with errors[], built in UnreadableRequest;
// - everything else is refused by the use case with its own code (422 validation_failed, 400 invalid_experience, 428 if_match_required, ...).
// Model validators are off, so [Required] on an action parameter only marks it as required in OpenAPI.
builder.Services.AddControllers(options =>
    {
        options.ModelValidatorProviders.Clear();
        var messages = options.ModelBindingMessageProvider;
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "Żądanie wymaga treści.");
        messages.SetValueMustNotBeNullAccessor(_ => "Wartość jest wymagana.");
        messages.SetAttemptedValueIsInvalidAccessor((value, name) => $"Wartość '{value}' parametru {name} ma zły format.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"Wartość '{value}' ma zły format.");
        messages.SetUnknownValueIsInvalidAccessor(name => $"Wartość parametru {name} ma zły format.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Wartość ma zły format.");
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.RespectRequiredConstructorParameters = true;
        options.AllowInputFormatterExceptionMessages = false; // the JSON reader's message names .NET types; UnreadableRequest gives its own text
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = UnreadableRequest.Problem;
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
app.UseStatusCodePages(); // pusta odpowiedź 4xx/5xx (401/403 z autoryzacji, 404 i 405 z routingu, 415 z wiązania) dostaje problem+json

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

static string ProblemCode(int status)
{
    return status switch
    {
        StatusCodes.Status400BadRequest => "bad_request",
        StatusCodes.Status401Unauthorized => "unauthorized",
        StatusCodes.Status403Forbidden => "forbidden",
        StatusCodes.Status404NotFound => "not_found",
        StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
        StatusCodes.Status413PayloadTooLarge => "payload_too_large",
        StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
        StatusCodes.Status503ServiceUnavailable => "retry_later",
        >= 500 => "internal_error",
        _ => "http_" + status,
    };
}

public partial class Program;
