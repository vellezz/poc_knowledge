using Materials.Catalog.Infrastructure.Persistence.Configurations;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using ContentsDomain = Materials.Catalog.Domain.Contents;
using CoursesDomain = Materials.Catalog.Domain.Courses;
using Model = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence;

/// <summary>
/// Model zapisu katalogu: agregaty domeny (materiały, kursy i ich wersje) zmapowane na te same tabele i kolumny co
/// <see cref="CatalogDbContext"/>, który pozostaje właścicielem schematu i migracji oraz obsługuje stronę odczytu.
/// Poza agregatami mapuje to, czego potrzebują zapisy: słowniki (tylko odczyt istnienia kodów), dziennik obiegu i outbox
/// (te mapowania są wspólne z <see cref="CatalogDbContext"/>). Nie ma migracji ani filtrów zapytań na agregatach:
/// repozytoria mówią wprost, czy widzą usuniętych rodziców.
/// </summary>
public sealed class CatalogWriteDbContext(DbContextOptions<CatalogWriteDbContext> options) : DbContext(options)
{
    private readonly List<IHasDomainEvents> _enlisted = [];

    internal DbSet<ContentsDomain.Content> Contents => Set<ContentsDomain.Content>();
    internal DbSet<ContentsDomain.ContentVersion> ContentVersions => Set<ContentsDomain.ContentVersion>();
    internal DbSet<CoursesDomain.Course> Courses => Set<CoursesDomain.Course>();
    internal DbSet<CoursesDomain.CourseVersion> CourseVersions => Set<CoursesDomain.CourseVersion>();
    internal DbSet<Model.WorkflowLog> WorkflowLogs => Set<Model.WorkflowLog>();
    internal DbSet<Model.Tag> Tags => Set<Model.Tag>();
    internal DbSet<Model.Person> People => Set<Model.Person>();
    internal DbSet<Model.Term> Terms => Set<Model.Term>();
    internal DbSet<Model.Experience> Experiences => Set<Model.Experience>();
    internal DbSet<Model.Language> Languages => Set<Model.Language>();
    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options.UseSqlServer(connectionString);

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
        modelBuilder.ApplyConfiguration(new TagConfiguration());
        modelBuilder.ApplyConfiguration(new PersonConfiguration());
        modelBuilder.ApplyConfiguration(new TermConfiguration());
        modelBuilder.ApplyConfiguration(new ExperienceConfiguration());
        modelBuilder.ApplyConfiguration(new LanguageConfiguration());
    }
}
