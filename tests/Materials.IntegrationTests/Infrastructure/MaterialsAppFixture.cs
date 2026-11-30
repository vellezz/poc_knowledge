using System.Net.Http.Headers;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Materials.Activity;
using Materials.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Materials.IntegrationTests.Infrastructure;

/// <summary>
/// Prawdziwy SQL Server i Meilisearch (Testcontainers) oraz aplikacja hostowana w pamięci.
/// Jedna instancja na kolekcję "app".
/// </summary>
public sealed class MaterialsAppFixture : IAsyncLifetime
{
    private const int MeilisearchPort = 7700;
    private const string MeilisearchKey = "materials-tests-master-key";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly IContainer _meilisearch = new ContainerBuilder("getmeili/meilisearch:v1.12")
        .WithPortBinding(MeilisearchPort, true)
        .WithEnvironment("MEILI_MASTER_KEY", MeilisearchKey)
        .WithEnvironment("MEILI_ENV", "development")
        .WithEnvironment("MEILI_NO_ANALYTICS", "true")
        .WithWaitStrategy(Wait.ForUnixContainer()
            .UntilHttpRequestIsSucceeded(r => r.ForPort(MeilisearchPort).ForPath("/health")))
        .Build();

    private WebApplicationFactory<Program>? _factory;

    private WebApplicationFactory<Program> Factory
        => _factory ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _meilisearch.StartAsync());

        var meilisearchUrl = $"http://{_meilisearch.Hostname}:{_meilisearch.GetMappedPublicPort(MeilisearchPort)}";
        var connectionString = _sql.GetConnectionString();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Materials", connectionString);
            builder.UseSetting("Meilisearch:Url", meilisearchUrl);
            builder.UseSetting("Meilisearch:ApiKey", MeilisearchKey);
            builder.UseSetting("Auth:Issuer", TestIdentity.Issuer);
            builder.UseSetting("Auth:Audience", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ActivityDbContext>().Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        await _meilisearch.DisposeAsync();
        await _sql.DisposeAsync();
    }

    public HttpClient CreateClient(TestIdentity identity)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.CreateToken());
        if (identity.Language is not null)
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(identity.Language);
        return client;
    }

    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    /// <summary>Usługa z głównego kontenera DI (nadaje się do usług singleton; zakresowe tworzy się przez własny scope).</summary>
    public T Service<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    /// <summary>Czyści wszystkie tabele obu modeli EF, dzieci przed rodzicami. Bez encji nic nie robi.</summary>
    public async Task ResetAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await ClearAsync(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        await ClearAsync(scope.ServiceProvider.GetRequiredService<ActivityDbContext>());
    }

    private static async Task ClearAsync(DbContext db)
    {
        foreach (var entityType in DeletionOrder(db.Model))
        {
            var table = entityType.GetTableName()!;
            var schema = entityType.GetSchema();
            var qualified = schema is null ? $"[{table}]" : $"[{schema}].[{table}]";
            var sql = "DELETE FROM " + qualified;
            await db.Database.ExecuteSqlRawAsync(sql);
        }
    }

    /// <summary>Tabele posortowane tak, by tabele zależne (z kluczem obcym) były czyszczone przed tabelami, na które wskazują.</summary>
    private static List<IEntityType> DeletionOrder(IModel model)
    {
        var entities = model.GetEntityTypes()
            .Where(e => e.GetTableName() is not null && e.GetViewName() is null)
            .DistinctBy(e => (e.GetSchema(), e.GetTableName()))
            .ToList();

        var ordered = new List<IEntityType>();
        var visited = new HashSet<IEntityType>();

        void Visit(IEntityType entity)
        {
            if (!visited.Add(entity))
                return;
            foreach (var dependent in entities.Where(e => e.GetForeignKeys().Any(fk => fk.PrincipalEntityType == entity)))
                Visit(dependent);
            ordered.Add(entity);
        }

        entities.ForEach(Visit);
        return ordered;
    }
}

[CollectionDefinition("app")]
public sealed class AppCollection : ICollectionFixture<MaterialsAppFixture>;
