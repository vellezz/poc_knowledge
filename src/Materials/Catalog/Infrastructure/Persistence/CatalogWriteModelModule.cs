using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.IntegrationEvents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Experiences;
using Materials.Catalog.Domain.Languages;
using Materials.Catalog.Domain.Persons;
using Materials.Catalog.Domain.Tags;
using Materials.Catalog.Domain.Terms;
using Materials.Catalog.Infrastructure.Persistence.Repositories;
using Materials.Catalog.Infrastructure.Persistence.WriteModel;
using Materials.Shared.Application;
using Materials.Shared.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Catalog.Infrastructure.Persistence;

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

        // Potok komend katalogu (ICatalogCommand): transakcja, zapis jednostki pracy, przegrana współbieżności.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CatalogTransactionBehavior<,>));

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
