using Media.Api.Auth;
using Media.Api.Http;
using Media.Application;
using Media.Application.Security;
using Media.Infrastructure;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Storage;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc.Controllers;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMediaAuth();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DatabaseBusyExceptionHandler>(); // wyczerpane ponowienia EF po błędzie przejściowym: 503 retry_later

// The model binder refuses a request it cannot read (400 bad_request with errors[]); everything else is refused by the use case with its own code.
builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear())
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.RespectRequiredConstructorParameters = true;
        options.AllowInputFormatterExceptionMessages = false;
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
        if (action.MethodInfo.IsDefined(typeof(DisableFormValueModelBindingAttribute), inherit: false))
        {
            operation.RequestBody = MultipartFile.OpenApiBody();
        }
    }

    return Task.CompletedTask;
}));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<MediaDbContext>(MediaDbContext.HealthCheckName)
    .AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name);

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz").AllowAnonymous();
if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options.HideDeveloperTools().DisableAgent()).AllowAnonymous(); // bez paska narzędzi (reklama chmury Scalara) i bez ich czatu AI
}

app.MapControllers();

app.Run();

public partial class Program;
