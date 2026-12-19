using System.Net;
using System.Net.Mime;
using System.Text;
using Admin.Bff;
using Admin.Bff.Clients.Materials;
using Admin.Bff.Clients.Media;
using Admin.Bff.Controllers;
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
builder.Services.AddOptions<DevTokenOptions>().BindConfiguration("DevToken");
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddProblemDetails();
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
            Title = "Admin BFF",
            Version = "v1",
            Description = "BFF panelu redakcyjnego: materiały, kursy, wersje, obieg i słowniki serwisu materiałów.",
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
        if (context.Description.ActionDescriptor is ControllerActionDescriptor { ControllerTypeInfo: var controller } && controller == typeof(DevTokenController))
            DevTokenController.Describe(operation, context.ApplicationServices.GetRequiredService<IOptions<DevTokenOptions>>().Value);
        // An anonymous action (the test token) asks for no token.
        if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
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

builder.Services.AddOptions<MediaServiceOptions>().BindConfiguration("Downstream:Media")
    .ValidateDataAnnotations()
    .Validate(options => options.BaseAddress is null or { IsAbsoluteUri: true, Scheme: "http" or "https" },
        "'BaseAddress' serwisu musi być bezwzględnym adresem http albo https.")
    .ValidateOnStart();
var media = builder.Services
    .AddHttpClient("Media", (provider, http) =>
        http.BaseAddress = provider.GetRequiredService<IOptions<MediaServiceOptions>>().Value.BaseAddress)
    .AddTypedClient(http => RestService.For<IMediaApi>(http));
media.AddStandardResilienceHandler().Configure(options =>
{
    builder.Configuration.GetSection("Downstream:Media:Resilience").Bind(options);
    options.Retry.DisableForUnsafeHttpMethods();
    options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsServiceFailure(args.Outcome));
});
media.AddHeaderPropagation();
// An upload of a large audio file outlasts the total timeout of the standard handler, so it has a client of its own
// without that handler; the editor aborting the request cancels it.
builder.Services
    .AddHttpClient(MediaController.UploadClient, (provider, http) =>
    {
        http.BaseAddress = provider.GetRequiredService<IOptions<MediaServiceOptions>>().Value.BaseAddress;
        http.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddHeaderPropagation();
// A file plays for as long as the editor listens, so no time limit and no retries here; a broken one is asked for again with Range.
builder.Services.AddHttpClient(MediaContentController.ClientName, (provider, http) =>
{
    http.BaseAddress = provider.GetRequiredService<IOptions<MediaServiceOptions>>().Value.BaseAddress;
    http.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddOptions<PublicAddressOptions>().Bind(builder.Configuration)
    .Validate(options => options.PublicBaseUrl is null or { IsAbsoluteUri: true, Scheme: "http" or "https" },
        "PublicBaseUrl musi być bezwzględnym adresem http albo https.")
    .ValidateOnStart();
builder.Services.AddScoped<MediaChecks>();

// The panel runs on an origin of its own; its token travels in a header, so no credentials are allowed.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyMethod()
    .AllowAnyHeader()
    .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseHeaderPropagation();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/healthz").AllowAnonymous();
if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options.AddDocument("public").HideDeveloperTools().DisableAgent()).AllowAnonymous(); // bez paska narzędzi (reklama chmury Scalara) i bez ich czatu AI
}

app.MapControllers();

app.Run();

static bool IsServiceFailure(Outcome<HttpResponseMessage> outcome) => outcome switch
{
    { Exception: HttpRequestException or TimeoutRejectedException } => true,
    { Result.StatusCode: HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout } => true,
    _ => false,
};

public partial class Program;
