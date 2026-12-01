using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.IntegrationEvents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Infrastructure.Persistence.Repositories;
using Materials.Catalog.Infrastructure.Persistence.WriteModel;
using Materials.Shared.Application;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Catalog.Infrastructure.Persistence;

public static class CatalogWriteModelModule
{
    /// <summary>
    /// Strona zapisu katalogu: kontekst modelu zapisu, repozytoria agregatów, katalog odwołań, jednostka pracy
    /// z tłumaczami zdarzeń na kontrakty i rozpoznawanie przegranych współbieżności. Kontekst zapisu dostaje konfigurację
    /// dostawcy zarejestrowanego <see cref="CatalogDbContext"/> (to ta sama baza katalogu: połączenie, interceptory, ostrzeżenia),
    /// więc wymaga jego wcześniejszej rejestracji.
    /// </summary>
    public static IServiceCollection AddCatalogWriteModel(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped(sp => new DbContextOptions<CatalogWriteDbContext>(
            sp.GetRequiredService<DbContextOptions<CatalogDbContext>>().Extensions.ToDictionary(e => e.GetType())));
        services.AddScoped<CatalogWriteDbContext>();

        services.AddScoped<IContentRepository, ContentRepository>();
        services.AddScoped<IContentVersionRepository, ContentVersionRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICourseVersionRepository, CourseVersionRepository>();
        services.AddScoped<IReferenceDirectory, ReferenceDirectory>();
        services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();

        services.AddSingleton<IIntegrationEventTranslator, ContentVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, ContentVersionWithdrawnTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionWithdrawnTranslator>();

        services.AddSingleton<IPersistenceErrors>(new SqlPersistenceErrors(
        [
            new UniqueRuleIndex(CatalogUniqueRules.ContentSlug, ContentWriteConfiguration.SlugIndex),
            new UniqueRuleIndex(CatalogUniqueRules.CourseSlug, CourseWriteConfiguration.SlugIndex),
            new UniqueRuleIndex(CatalogUniqueRules.ContentVersionNo, ContentVersionWriteConfiguration.VersionNoIndex),
            new UniqueRuleIndex(CatalogUniqueRules.CourseVersionNo, CourseVersionWriteConfiguration.VersionNoIndex),
        ]));
        return services;
    }
}
