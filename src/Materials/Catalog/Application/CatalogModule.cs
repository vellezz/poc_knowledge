using Materials.Catalog.Application.Contents;
using Materials.Catalog.Application.Courses;
using Materials.Catalog.Application.Dictionaries;
using Materials.Catalog.Application.Reading;
using Materials.Catalog.Application.Versions;
using Materials.Catalog.Application.Workflow;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Outbox;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Catalog.Application;

public static class CatalogModule
{
    /// <summary>Serwisy katalogu wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu).</summary>
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddEfOutboxSource<CatalogDbContext>("catalog");
        services.AddScoped<ContentService>();
        services.AddScoped<ContentVersionService>();
        services.AddScoped<WorkflowService>();
        services.AddScoped<WorkflowQueries>();
        services.AddScoped<ContentDeletionService>();
        services.AddScoped<CourseService>();
        services.AddScoped<CourseVersionService>();
        services.AddScoped<CourseDeletionService>();
        services.AddScoped<TagService>();
        services.AddScoped<PersonService>();
        services.AddScoped<TermService>();
        services.AddScoped<DictionaryService>();
        services.AddScoped<ContentReadService>();
        services.AddScoped<CourseReadService>();
        services.AddScoped<SyncService>();
        services.AddScoped<ReferenceQueryService>();
        services.AddScoped<SearchSourceService>();
        return services;
    }
}
