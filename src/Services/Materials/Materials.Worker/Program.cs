using MassTransit;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Storage;
using Materials.Worker;
using Materials.Worker.Consumers;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ICurrentUser, NoCurrentUser>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, OutboxDelivery.Enabled, bus =>
{
    bus.AddConsumer<QuizCompletedConsumer>();
    bus.AddConsumer<ContentPublishedConsumer>();
    bus.AddConsumer<ContentWithdrawnConsumer>();
});

var healthChecks = builder.Services.AddHealthChecks()
    .AddCheck<SqlServerHealthCheck>(SqlServerHealthCheck.Name)
    .AddCheck<MigrationsAppliedHealthCheck>(MigrationsAppliedHealthCheck.Name)
    .AddCheck<RabbitMqHealthCheck>(RabbitMqHealthCheck.Name);
if (builder.Configuration.GetSection(S3StorageOptions.Section).Exists())
    healthChecks.AddCheck<S3StorageHealthCheck>(S3StorageHealthCheck.Name);

var app = builder.Build();

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/healthz");

app.Run();

public partial class Program;
