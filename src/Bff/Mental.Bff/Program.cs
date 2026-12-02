using System.Net;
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
using Microsoft.OpenApi;
using Polly;
using Polly.Timeout;
using Refit;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration, IHostEnvironment>((options, config, environment) =>
    {
        var authority = config["Auth:Authority"] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException("Brak wymaganej konfiguracji 'Auth:Authority'.");
        var audiences = config.GetSection("Auth:Audiences").Get<string[]>() is { Length: > 0 } list
            ? list
            : throw new InvalidOperationException("Brak wymaganej konfiguracji 'Auth:Audiences'.");

        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAudiences = audiences,
            NameClaimType = "sub",
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
        };

        if (config["Auth:SigningKey"] is not { Length: > 0 } signingKey)
        {
            options.Authority = authority;
            return;
        }

        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            throw new InvalidOperationException(
                $"Auth:SigningKey (klucz testowy) jest dozwolony tylko w środowisku Development albo Testing, nie w {environment.EnvironmentName}.");

        options.TokenValidationParameters.ValidIssuer = authority;
        options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
    })
    .ValidateOnStart();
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
    .Validate(options => options.HasValidBaseAddress, "'BaseAddress' serwisu musi być bezwzględnym adresem http albo https.")
    .ValidateOnStart();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<UserTokenForwardingHandler>();
var materials = builder.Services
    .AddHttpClient("Materials", (provider, http) =>
        http.BaseAddress = new Uri(provider.GetRequiredService<IOptions<MaterialsServiceOptions>>().Value.BaseAddress!))
    .AddTypedClient(http => RestService.For<IMaterialsApi>(http));
materials.AddStandardResilienceHandler().Configure(options =>
{
    builder.Configuration.GetSection("Downstream:Materials:Resilience").Bind(options);
    options.Retry.DisableForUnsafeHttpMethods();
    options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsServiceFailure(args.Outcome));
});
materials.AddHttpMessageHandler<UserTokenForwardingHandler>();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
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
