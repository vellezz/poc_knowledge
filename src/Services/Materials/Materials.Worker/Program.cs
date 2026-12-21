using MassTransit;
using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Infrastructure;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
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
    bus.AddConsumer<CoursePublishedConsumer>();
    bus.AddConsumer<CourseWithdrawnConsumer>();
});

builder.Services.AddOptions<ClientEventCleanupOptions>().BindConfiguration(ClientEventCleanupOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddHostedService<ClientEventCleanupService>();
builder.Services.AddOptions<BinCleanupOptions>().BindConfiguration(BinCleanupOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddHostedService<BinCleanupService>();
builder.Services.AddOptions<ScheduledPublicationOptions>().BindConfiguration(ScheduledPublicationOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddHostedService<ScheduledPublicationService>();
builder.Services.AddHostedService<EditorialSearchSyncService>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<MaterialsDbContext>(MaterialsDbContext.HealthCheckName);

var app = builder.Build();

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/healthz");

app.Run();

public partial class Program;
