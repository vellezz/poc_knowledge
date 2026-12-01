using Materials.Activity.Completion;
using Materials.Activity.Courses;
using Materials.Activity.Ingest;
using Materials.Activity.Ingest.Appliers;
using Materials.Activity.Reading;
using Materials.Shared.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Activity;

public static class ActivityModule
{
    /// <summary>
    /// Serwisy Aktywności wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu) i outbox modułu.
    /// Port <see cref="Ports.ICatalogFacts"/> rejestruje host.
    /// </summary>
    public static IServiceCollection AddActivityModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddEfOutboxSource<ActivityDbContext>("activity");
        services.AddScoped<ClientEventProcessor>();
        services.AddScoped<EventChecks>();
        services.AddScoped<ContentStateWriter>();
        services.AddScoped<IClientEventApplier, ContentOpenedApplier>();
        services.AddScoped<IClientEventApplier, ProgressApplier>();
        services.AddScoped<IClientEventApplier, ChecklistItemApplier>();
        services.AddScoped<IClientEventApplier, RatingApplier>();
        services.AddScoped<IClientEventApplier, FavoriteAddedApplier>();
        services.AddScoped<IClientEventApplier, FavoriteRemovedApplier>();
        services.AddScoped<IClientEventApplier, CourseEnrolledApplier>();
        services.AddScoped<IClientEventApplier, LessonOpenedApplier>();
        services.AddScoped<EnrollmentService>();
        services.AddScoped<CompletionEvaluator>();
        services.AddScoped<QuizCompletedHandler>();
        services.AddScoped<ActivityReadService>();
        return services;
    }
}
