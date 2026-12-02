using MassTransit;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;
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

var app = builder.Build();

app.MapHealthChecks(HealthTags.LivePath, new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(HealthTags.ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Ready) });
app.MapHealthChecks(HealthTags.StartupPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Startup) });
app.MapHealthChecks(HealthTags.ReportPath);

app.Run();

public partial class Program;
