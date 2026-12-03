using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json.Serialization;
using Mental.Bff;
using Mental.Bff.Clients.Materials;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;
using Polly;
using Polly.Timeout;
using Refit;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<AuthOptions>().BindConfiguration("Auth")
    .ValidateDataAnnotations()
    .Validate<IHostEnvironment>(
        (auth, environment) => auth.SigningKey is not { Length: > 0 } || environment.IsDevelopment() || environment.IsEnvironment("Testing"),
        "Auth:SigningKey (klucz testowy) jest dozwolony tylko w środowisku Development albo Testing.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>>((options, configured) =>
    {
        var auth = configured.Value;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudiences = auth.Audiences,
            NameClaimType = "sub",
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
        };

        if (auth.SigningKey is not { Length: > 0 } signingKey)
        {
            options.Authority = auth.Authority;
            return;
        }

        options.TokenValidationParameters.ValidIssuer = auth.Authority;
        options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
    })
    .ValidateOnStart(); // built at start, and with it AuthOptions is read and validated
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
    context.ProblemDetails.Extensions.TryAdd("code", ProblemCode(status));
    context.ProblemDetails.Extensions.Remove("exception");
});
builder.Services.AddHealthChecks();

builder.Services.AddControllers(options =>
    {
        options.ModelValidatorProviders.Clear();
        options.Filters.Add<DownstreamExceptionFilter>();

        // What every action can answer is declared once; an action adds only its own statuses.
        int[] commonProblems =
        [
            StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden,
            StatusCodes.Status503ServiceUnavailable, StatusCodes.Status504GatewayTimeout,
        ];
        foreach (var status in commonProblems)
        {
            options.Filters.Add(new ProducesResponseTypeAttribute<Microsoft.AspNetCore.Mvc.ProblemDetails>(status, MediaTypeNames.Application.ProblemJson));
        }
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(StatusCodes.Status400BadRequest);
    });

builder.Services.AddOpenApi("public", options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new OpenApiInfo
        {
            Title = "Mental BFF",
            Version = "v1",
            Description = "BFF experience mental: materiały czytelnika i dane użytkownika z serwisu materiałów.",
        };
        document.Servers = [];
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Token użytkownika z CIAM (odbiorca tego BFF-a i serwisu); BFF przekazuje go serwisowi bez zmian.",
        };
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        if (context.Description.ActionDescriptor is ControllerActionDescriptor action)
            operation.OperationId = $"{action.ControllerName}_{action.ActionName}";
        operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = [] }];
        return Task.CompletedTask;
    });
});

builder.Services.AddOptions<MaterialsServiceOptions>().BindConfiguration("Downstream:Materials")
    .ValidateDataAnnotations()
    .Validate(options => options.BaseAddress is null or { IsAbsoluteUri: true, Scheme: "http" or "https" },
        "'BaseAddress' serwisu musi być bezwzględnym adresem http albo https.")
    .ValidateOnStart();
builder.Services.AddHeaderPropagation(options => options.Headers.Add(HeaderNames.Authorization));
var materials = builder.Services
    .AddHttpClient("Materials", (provider, http) =>
        http.BaseAddress = provider.GetRequiredService<IOptions<MaterialsServiceOptions>>().Value.BaseAddress)
    .AddTypedClient(http => RestService.For<IMaterialsApi>(http));
materials.AddStandardResilienceHandler().Configure(options =>
{
    builder.Configuration.GetSection("Downstream:Materials:Resilience").Bind(options);
    options.Retry.DisableForUnsafeHttpMethods();
    options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsServiceFailure(args.Outcome));
});
materials.AddHeaderPropagation();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseHeaderPropagation();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz").AllowAnonymous();
if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options.AddDocument("public")).AllowAnonymous();
}

app.MapControllers();

app.Run();

static bool IsServiceFailure(Outcome<HttpResponseMessage> outcome) => outcome switch
{
    { Exception: HttpRequestException or TimeoutRejectedException } => true,
    { Result.StatusCode: HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout } => true,
    _ => false,
};

static string ProblemCode(int status) => status switch
{
    StatusCodes.Status400BadRequest => "bad_request",
    StatusCodes.Status401Unauthorized => "unauthorized",
    StatusCodes.Status403Forbidden => "forbidden",
    StatusCodes.Status404NotFound => "not_found",
    StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
    StatusCodes.Status413PayloadTooLarge => "payload_too_large",
    StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
    StatusCodes.Status503ServiceUnavailable => "downstream.unavailable",
    StatusCodes.Status504GatewayTimeout => "downstream.timeout",
    >= 500 => "internal_error",
    _ => "http_" + status,
};

public partial class Program;
