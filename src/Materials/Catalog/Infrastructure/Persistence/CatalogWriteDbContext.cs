using Materials.Catalog.Infrastructure.Persistence.Configurations;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ContentsDomain = Materials.Catalog.Domain.Contents;
using ContentVersionsDomain = Materials.Catalog.Domain.ContentVersions;
using CoursesDomain = Materials.Catalog.Domain.Courses;
using CourseVersionsDomain = Materials.Catalog.Domain.CourseVersions;
using ExperiencesDomain = Materials.Catalog.Domain.Experiences;
using LanguagesDomain = Materials.Catalog.Domain.Languages;
using Model = Materials.Catalog.Infrastructure.Persistence.ReadModel;
using PersonsDomain = Materials.Catalog.Domain.Persons;
using TagsDomain = Materials.Catalog.Domain.Tags;
using TermsDomain = Materials.Catalog.Domain.Terms;

namespace Materials.Catalog.Infrastructure.Persistence;

/// <summary>
/// Model zapisu katalogu: agregaty domeny (materiały, kursy, ich wersje i słowniki) zmapowane na te same tabele i kolumny co
/// <see cref="CatalogDbContext"/>, który pozostaje właścicielem schematu i migracji oraz obsługuje stronę odczytu.
/// Poza agregatami mapuje dziennik obiegu i outbox (te mapowania są wspólne z <see cref="CatalogDbContext"/>). Nie ma
/// migracji ani filtrów zapytań na agregatach: repozytoria mówią wprost, czy widzą usuniętych rodziców i usunięte pojęcia.
/// </summary>
public sealed class CatalogWriteDbContext(DbContextOptions<CatalogWriteDbContext> options) : DbContext(options)
{
    private readonly List<IHasDomainEvents> _enlisted = [];

    internal DbSet<ContentsDomain.Content> Contents => Set<ContentsDomain.Content>();
    internal DbSet<ContentVersionsDomain.ContentVersion> ContentVersions => Set<ContentVersionsDomain.ContentVersion>();
    internal DbSet<CoursesDomain.Course> Courses => Set<CoursesDomain.Course>();
    internal DbSet<CourseVersionsDomain.CourseVersion> CourseVersions => Set<CourseVersionsDomain.CourseVersion>();
    internal DbSet<Model.WorkflowLog> WorkflowLogs => Set<Model.WorkflowLog>();
    internal DbSet<TagsDomain.Tag> Tags => Set<TagsDomain.Tag>();
    internal DbSet<PersonsDomain.Person> People => Set<PersonsDomain.Person>();
    internal DbSet<TermsDomain.Term> Terms => Set<TermsDomain.Term>();
    internal DbSet<ExperiencesDomain.Experience> Experiences => Set<ExperiencesDomain.Experience>();
    internal DbSet<LanguagesDomain.Language> Languages => Set<LanguagesDomain.Language>();
    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Dostawca bazy modelu zapisu: SQL Server pod podanym połączeniem.</summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options.UseSqlServer(connectionString);

    /// <summary>
    /// Konfiguracja z bazy katalogu (<paramref name="catalog"/>, opcje <see cref="CatalogDbContext"/>): przejmuje wprost tylko
    /// połączenie i interceptory, a dostawcę ustawia <see cref="Configure"/>. Model, filtry, ostrzeżenia ani inne rozszerzenia
    /// kontekstu odczytu nie przechodzą (np. przyszły <c>UseModel</c> kontekstu odczytu nie może podmienić modelu zapisu).
    /// </summary>
    public static void ConfigureFrom(DbContextOptionsBuilder options, IDbContextOptions catalog)
    {
        var relational = RelationalOptionsExtension.Extract(catalog);
        if (relational.Connection is { } connection)
        {
            options.UseSqlServer(connection);
        }
        else
        {
            Configure(options, relational.ConnectionString
                               ?? throw new InvalidOperationException("Konfiguracja bazy katalogu nie ma połączenia."));
        }

        if (catalog.FindExtension<CoreOptionsExtension>()?.Interceptors is { } interceptors)
        {
            options.AddInterceptors(interceptors);
        }
    }

    /// <summary>Agregat wydany przez repozytorium (także bez śledzenia zmian): jego zdarzenia zbierze jednostka pracy.</summary>
    internal T Enlist<T>(T aggregate)
        where T : class, IHasDomainEvents
    {
        if (!_enlisted.Contains(aggregate))
        {
            _enlisted.Add(aggregate);
        }

        return aggregate;
    }

    /// <summary>Porzuca śledzone zmiany i wydane agregaty.</summary>
    internal void DiscardChanges()
    {
        ChangeTracker.Clear();
        _enlisted.Clear();
    }

    /// <summary>Agregaty, których zdarzenia mają trafić do zapisu: wydane przez repozytoria i śledzone (nowe).</summary>
    internal IReadOnlyList<IHasDomainEvents> EventSources()
        => [.. _enlisted.Concat(ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity)).Distinct()];

    /// <summary>Znaczniki czasu jak w <see cref="CatalogDbContext"/>: <c>datetime2</c> z wartością w UTC (D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(CatalogDbContext.Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogWriteDbContext).Assembly,
            type => type.Namespace == typeof(CatalogWriteDbContext).Namespace + ".WriteModel");

        // Mapowania wspólne z modelem odczytu (te same klasy i konfiguracje).
        modelBuilder.ApplyConfiguration(new WorkflowLogConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
