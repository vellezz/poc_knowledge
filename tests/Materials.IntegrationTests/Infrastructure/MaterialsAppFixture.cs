using System.Net.Http.Headers;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.Extensions.Configuration;
using Meilisearch;
using Meilisearch.QueryParameters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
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
    public const string MeilisearchKey = "materials-tests-master-key";

    /// <summary>Prefiks indeksów tego uruchomienia testów; <see cref="ResetAsync"/> czyści dokumenty indeksów z tym prefiksem.</summary>
    public string IndexPrefix { get; } = $"t{Guid.NewGuid():N}"[..9] + "_contents_";

    /// <summary>Adres kontenera Meilisearch (do sprawdzania indeksu wprost w testach).</summary>
    public string MeilisearchUrl { get; private set; } = string.Empty;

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
    private MeilisearchClient? _engine;

    private WebApplicationFactory<Program> Factory
        => _factory ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _meilisearch.StartAsync());

        var meilisearchUrl = $"http://{_meilisearch.Hostname}:{_meilisearch.GetMappedPublicPort(MeilisearchPort)}";
        MeilisearchUrl = meilisearchUrl;
        _engine = new MeilisearchClient(meilisearchUrl, MeilisearchKey);
        var connectionString = _sql.GetConnectionString();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Materials", connectionString);
            builder.UseSetting("Meilisearch:Url", meilisearchUrl);
            builder.UseSetting("Meilisearch:ApiKey", MeilisearchKey);
            builder.UseSetting("Meilisearch:IndexPrefix", IndexPrefix);
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("Auth:Audiences:0", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
            builder.UseSetting("Outbox:Enabled", "false"); // timer nie chodzi w testach; testy wołają DispatchOnceAsync
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>().Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        await _meilisearch.DisposeAsync();
        await _sql.DisposeAsync();
    }

    public HttpClient CreateClient(TestIdentity identity, WebApplicationFactory<Program>? factory = null)
    {
        // Jak BFF: token użytkownika bez zmian, experience i język jako jawne parametry żądań czytelnika.
        // Te same obsługi co CreateClient() (przekierowania buforują treść i ustawiają Content-Length), na końcu parametry czytelnika.
        var client = (factory ?? Factory).CreateDefaultClient(
            new RedirectHandler(), new CookieContainerHandler(), new ReaderParametersHandler(identity.Experience, identity.Language));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.CreateToken());
        return client;
    }

    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    /// <summary>
    /// Obsługa HTTP prowadząca wprost do wspólnego hosta serwisu w pamięci, bez dodatków klienta testowego (token i parametry
    /// podaje wywołujący). Dla BFF-ów w <c>tests/Bff/Bff.Tests</c>: ich klient serwisu dostaje ją jako główną obsługę.
    /// </summary>
    public HttpMessageHandler CreateServerHandler() => Factory.Server.CreateHandler();

    /// <summary>
    /// Osobny host aplikacji (ta sama baza) z podmienionymi usługami, np. interceptorem EF. Wywołujący go zwalnia;
    /// klienta tworzy się przez <see cref="CreateClient(TestIdentity, WebApplicationFactory{Program}?)"/>.
    /// </summary>
    public WebApplicationFactory<Program> WithServices(Action<IServiceCollection> configure)
        => Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(configure));

    /// <summary>
    /// Osobny host aplikacji na innej bazie (np. jednorazowej, tworzonej przez test). Wspólny host i jego konfiguracja
    /// zostają nietknięte. Wywołujący go zwalnia.
    /// </summary>
    public WebApplicationFactory<Program> WithConnectionString(string connectionString)
        => Factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Materials", connectionString));

    /// <summary>Osobny host aplikacji z jednym ustawieniem konfiguracji nadpisanym (np. nieosiągalnym adresem silnika). Wywołujący go zwalnia.</summary>
    public WebApplicationFactory<Program> WithSetting(string key, string value)
        => Factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

    /// <summary>Osobny host aplikacji (ta sama baza) z dowolną dodatkową konfiguracją hosta. Wywołujący go zwalnia.</summary>
    public WebApplicationFactory<Program> Derive(Action<Microsoft.AspNetCore.Hosting.IWebHostBuilder> configure)
        => Factory.WithWebHostBuilder(configure);

    /// <summary>Osobny host aplikacji w innym środowisku (np. Production). Wywołujący go zwalnia.</summary>
    public WebApplicationFactory<Program> WithEnvironment(string environment)
        => Factory.WithWebHostBuilder(builder => Microsoft.AspNetCore.Hosting.HostingAbstractionsWebHostBuilderExtensions.UseEnvironment(builder, environment));

    /// <summary>
    /// Wstrzymuje kontener Meilisearch: adres zostaje ten sam (port nie zmienia się jak po zatrzymaniu i starcie), ale silnik
    /// nie odpowiada, więc żądania kończą się po <c>Meilisearch:RequestTimeout</c>.
    /// </summary>
    public Task PauseSearchEngineAsync() => _meilisearch.PauseAsync();

    /// <summary>Wznawia wstrzymany Meilisearch i czeka, aż jego <c>/health</c> odpowiada.</summary>
    public async Task UnpauseSearchEngineAsync()
    {
        await _meilisearch.UnpauseAsync();
        using var client = new HttpClient { BaseAddress = new Uri(MeilisearchUrl), Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (true)
        {
            try
            {
                using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);
                if (response.IsSuccessStatusCode)
                    return;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !TestContext.Current.CancellationToken.IsCancellationRequested)
            {
            }

            if (DateTimeOffset.UtcNow > deadline)
                throw new TimeoutException("Meilisearch nie odpowiada po wznowieniu.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Jeden przebieg dispatchera outboxa wspólnego hosta (dostarcza zdarzenia, m.in. do indeksowania wyszukiwania).</summary>
    public Task<int> DispatchOnceAsync() => Service<OutboxDispatcher>().DispatchOnceAsync(TestContext.Current.CancellationToken);

    /// <summary>Usługa z głównego kontenera DI (nadaje się do usług singleton; zakresowe tworzy się przez własny scope).</summary>
    public T Service<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    /// <summary>Tworzy zakres DI dla usług zakresowych (np. DbContext). Wywołujący go zwalnia.</summary>
    public AsyncServiceScope CreateScope() => Factory.Services.CreateAsyncScope();

    /// <summary>
    /// Wykonuje akcję na świeżym <see cref="TestDbContext"/> (zasiewanie i sprawdzanie wierszy wprost w bazie; model odczytu
    /// serwisu niczego nie zapisuje).
    /// </summary>
    internal async Task WithTestDbAsync(Func<TestDbContext, Task> action)
    {
        await using var db = CreateTestDb();
        await action(db);
    }

    /// <summary>Jak <see cref="WithTestDbAsync(Func{TestDbContext, Task})"/>, ale zwraca wynik.</summary>
    internal async Task<T> WithTestDbAsync<T>(Func<TestDbContext, Task<T>> action)
    {
        await using var db = CreateTestDb();
        return await action(db);
    }

    /// <summary>Nowy <see cref="TestDbContext"/> na bazie wspólnego hosta. Wywołujący go zwalnia.</summary>
    internal TestDbContext CreateTestDb() => TestDbContext.Create(Service<IConfiguration>().GetConnectionString("Materials")!);

    /// <summary>Wykonuje akcję na świeżym <see cref="MaterialsWriteDbContext"/> z własnego zakresu DI (np. outbox).</summary>
    public async Task WithWriteModelAsync(Func<MaterialsWriteDbContext, Task> action)
    {
        await using var scope = CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>());
    }

    /// <summary>Jak <see cref="WithWriteModelAsync(Func{MaterialsWriteDbContext, Task})"/>, ale zwraca wynik.</summary>
    public async Task<T> WithWriteModelAsync<T>(Func<MaterialsWriteDbContext, Task<T>> action)
    {
        await using var scope = CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>());
    }

    /// <summary>
    /// Czyści tabele modelu zapisu (właściciela schematu), dzieci przed rodzicami. Wiersze z danych początkowych (słowniki,
    /// HasData) zostają, reszta znika. Bez encji nic nie robi. Czyści też dokumenty indeksów wyszukiwania tego uruchomienia
    /// (indeksy i ich ustawienia zostają).
    /// </summary>
    public async Task ResetAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await ClearAsync(scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>());
        await ClearSearchAsync();
    }

    /// <summary>Usuwa wszystkie dokumenty z indeksów o prefiksie tego uruchomienia i czeka na zakończenie zadań silnika.</summary>
    public async Task ClearSearchAsync()
    {
        var client = _engine ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");
        var indexes = await client.GetAllIndexesAsync(new IndexesQuery { Limit = 1000 });
        foreach (var index in indexes.Results.Where(i => i.Uid.StartsWith(IndexPrefix, StringComparison.Ordinal)))
        {
            var task = await index.DeleteAllDocumentsAsync();
            var done = await client.WaitForTaskAsync(task.TaskUid, timeoutMs: 10_000);
            done.Status.Should().Be(TaskInfoStatus.Succeeded);
        }
    }

    private static async Task ClearAsync(DbContext db)
    {
        // Model projektowy zawiera dane początkowe (HasData), których model uruchomieniowy nie przechowuje.
        foreach (var entityType in DeletionOrder(db.GetService<IDesignTimeModel>().Model))
        {
            var table = entityType.GetTableName()!;
            var schema = entityType.GetSchema();
            var qualified = schema is null ? $"[{table}]" : $"[{schema}].[{table}]";
            var sql = "DELETE FROM " + qualified + SeedExclusion(entityType);
            await db.Database.ExecuteSqlRawAsync(sql);
        }

        foreach (var entityType in DeletionOrder(db.GetService<IDesignTimeModel>().Model))
            await RestoreSeedAsync(db, entityType);
    }

    /// <summary>Przywraca wiersze HasData do wartości początkowych (UPDATE istniejących, INSERT brakujących); SQL z nazw kolumn modelu.</summary>
    private static async Task RestoreSeedAsync(DbContext db, IEntityType entityType)
    {
        var table = entityType.GetTableName()!;
        var schema = entityType.GetSchema();
        var store = StoreObjectIdentifier.Table(table, schema);
        var qualified = schema is null ? $"[{table}]" : $"[{schema}].[{table}]";
        var key = entityType.FindPrimaryKey()!.Properties.Single();
        var keyColumn = key.GetColumnName(store)!;

        foreach (var row in entityType.GetSeedData(providerValues: true))
        {
            var columns = row.Keys.Select(name => entityType.FindProperty(name)!)
                .Select(p => (Property: p, Column: p.GetColumnName(store)!))
                .ToList();
            var parameters = columns.Select((c, i) => new SqlParameter($"@p{i}", row[c.Property.Name] ?? DBNull.Value)).ToList();
            var keyParameter = parameters[columns.FindIndex(c => c.Property == key)].ParameterName;

            var setters = columns.Select((c, i) => (c, i)).Where(t => t.c.Property != key)
                .Select(t => $"[{t.c.Column}] = @p{t.i}");
            var insertColumns = string.Join(", ", columns.Select(c => $"[{c.Column}]"));
            var insertValues = string.Join(", ", parameters.Select(p => p.ParameterName));

            var sql = $"IF EXISTS (SELECT 1 FROM {qualified} WHERE [{keyColumn}] = {keyParameter}) "
                      + $"UPDATE {qualified} SET {string.Join(", ", setters)} WHERE [{keyColumn}] = {keyParameter} "
                      + $"ELSE INSERT INTO {qualified} ({insertColumns}) VALUES ({insertValues})";
            await db.Database.ExecuteSqlRawAsync(sql, parameters.Cast<object>().ToArray());
        }
    }

    private static string SeedExclusion(IEntityType entityType)
    {
        var seeded = entityType.GetSeedData(providerValues: true).ToList();
        if (seeded.Count == 0)
            return string.Empty;

        var key = entityType.FindPrimaryKey()!.Properties.Single();
        var column = key.GetColumnName(StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema()));
        var ids = seeded.Select(row => $"'{row[key.Name]}'");
        return $" WHERE [{column}] NOT IN ({string.Join(", ", ids)})";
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
