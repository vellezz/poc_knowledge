using Materials.Catalog.Contents;
using Materials.Catalog.Courses;
using Materials.Catalog.Dictionaries;
using Materials.Catalog.Versions;
using Materials.Catalog.Workflow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Catalog;

public static class CatalogModule
{
    /// <summary>Serwisy katalogu wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu).</summary>
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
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
        return services;
    }
}
