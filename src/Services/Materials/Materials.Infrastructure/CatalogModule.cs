using Materials.Application.Availability;
using Materials.Application.Ports;
using Materials.Infrastructure.Features.Availability;
using Materials.Infrastructure.Features.Contents;
using Materials.Infrastructure.Features.Courses;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Features.Versions;
using Materials.Infrastructure.Features.Workflow;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence.Catalog;
using Materials.Infrastructure.Search.Indexing;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Infrastructure;

public static class CatalogModule
{
    /// <summary>
    /// Strona odczytu katalogu: serwisy zapytań wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu), porty
    /// odczytu dla innych kontekstów (<see cref="IReaderCatalog"/>, <see cref="IAvailableVersions"/>) i źródło outboxa.
    /// </summary>
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddEfOutboxSource<CatalogDbContext>("catalog");
        services.AddScoped<ContentQueries>();
        services.AddScoped<ContentVersionQueries>();
        services.AddScoped<WorkflowQueries>();
        services.AddScoped<CourseQueries>();
        services.AddScoped<CourseVersionQueries>();
        services.AddScoped<ReaderDictionary>();
        services.AddScoped<ContentReadService>();
        services.AddScoped<CourseReadService>();
        services.AddScoped<IReaderCatalog, ReaderCatalog>();
        services.AddScoped<IAvailableVersions, AvailableVersions>();
        services.AddScoped<SyncService>();
        services.AddScoped<ReferenceQueryService>();
        services.AddScoped<SearchSourceService>();
        return services;
    }
}
