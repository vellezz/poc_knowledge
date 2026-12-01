using Materials.Catalog.Application.Availability;
using Materials.Catalog.Application.Ports;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Queries.Availability;
using Materials.Catalog.Infrastructure.Queries.Contents;
using Materials.Catalog.Infrastructure.Queries.Courses;
using Materials.Catalog.Infrastructure.Queries.Reading;
using Materials.Catalog.Infrastructure.Queries.Versions;
using Materials.Catalog.Infrastructure.Queries.Workflow;
using Materials.Catalog.Infrastructure.Search.Indexing;
using Materials.Shared.Outbox;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Catalog.Infrastructure;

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
