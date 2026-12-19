using Media.Application;
using Media.Application.Security;
using Media.Infrastructure;
using Media.Infrastructure.Conversion;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Storage;
using Media.Worker;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ICurrentUser, NoCurrentUser>();
builder.Services.AddApplication();
builder.Services.AddVimeoProcessing();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConversion(builder.Configuration);
builder.Services.AddHostedService<VimeoBackgroundService>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<MediaDbContext>(MediaDbContext.HealthCheckName)
    .AddCheck<StorageHealthCheck>(StorageHealthCheck.Name);

var app = builder.Build();

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/healthz");

app.Run();
