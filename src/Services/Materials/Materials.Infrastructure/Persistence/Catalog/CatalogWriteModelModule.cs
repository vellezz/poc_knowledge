using Materials.Application;
using Materials.Application.BuildingBlocks;
using Materials.Application.Common;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence.Catalog.Repositories;
using Materials.Infrastructure.Persistence.Catalog.WriteModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Infrastructure.Persistence.Catalog;

public static class CatalogWriteModelModule
{
    /// <summary>
    /// Strona zapisu katalogu: kontekst modelu zapisu, repozytoria agregatów, katalog odwołań, jednostka pracy
    /// z tłumaczami zdarzeń na kontrakty i rozpoznawanie przegranych współbieżności. Kontekst zapisu dostaje połączenie
    /// i interceptory zarejestrowanego <see cref="CatalogDbContext"/> (to ta sama baza katalogu,
    /// <see cref="CatalogWriteDbContext.ConfigureFrom"/>), więc wymaga jego wcześniejszej rejestracji.
    /// </summary>
    public static IServiceCollection AddCatalogWriteModel(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<CatalogWriteDbContext>((sp, options) =>
            CatalogWriteDbContext.ConfigureFrom(options, sp.GetRequiredService<DbContextOptions<CatalogDbContext>>()));

        services.AddScoped<IContentRepository, ContentRepository>();
        services.AddScoped<IContentVersionRepository, ContentVersionRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICourseVersionRepository, CourseVersionRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<IPersonRepository, PersonRepository>();
        services.AddScoped<ITermRepository, TermRepository>();
        services.AddScoped<IExperienceRepository, ExperienceRepository>();
        services.AddScoped<ILanguageRepository, LanguageRepository>();
        services.AddScoped<IReferenceDirectory, ReferenceDirectory>();
        services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();
        services.AddScoped<ContentPublication>();

        // Potok komend katalogu (ICatalogCommand: transakcja, zapis jednostki pracy, przegrana współbieżności) i tłumacze
        // zdarzeń na kontrakty (typy wewnętrzne warstwy aplikacji).
        services.AddCatalogApplication();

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
