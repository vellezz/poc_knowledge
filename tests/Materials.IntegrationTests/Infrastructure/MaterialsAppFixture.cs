using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Materials.Api.Auth;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Infrastructure.Persistence.Write;
using MediatR;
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
using Testcontainers.RabbitMq;
using OutboxRow = MassTransit.EntityFrameworkCoreIntegration.OutboxMessage;

namespace Materials.IntegrationTests.Infrastructure;

/// <summary>
/// Prawdziwy SQL Server, Meilisearch i RabbitMQ (Testcontainers) oraz Api hostowane w pamięci. Api tylko zapisuje zdarzenia do
/// outboxa MassTransit (dostarcza je Worker, którego ta fixture nie uruchamia), więc wiersze outboxa zostają do sprawdzenia;
/// indeksowanie wyszukiwania test wywołuje sam (<see cref="IndexPendingAsync"/>). Jedna instancja na kolekcję "app".
/// </summary>
public sealed class MaterialsAppFixture : IAsyncLifetime
{
    private const int MeilisearchPort = 7700;
    public const string MeilisearchKey = "materials-tests-master-key";
    public const string BrokerUser = "materials";
    public const string BrokerPassword = "materials-tests";

    /// <summary>Stały port hosta brokera: po zatrzymaniu i ponownym starcie broker jest pod tym samym adresem.</summary>
    private readonly int _brokerPort = FreePort();
    private readonly RabbitMqContainer _broker;
    private long _indexedThrough;

    public MaterialsAppFixture()
        => _broker = new RabbitMqBuilder("rabbitmq:4")
            .WithUsername(BrokerUser)
            .WithPassword(BrokerPassword)
            .WithPortBinding(_brokerPort, RabbitMqBuilder.RabbitMqPort)
            .Build();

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

    /// <summary>Łańcuch połączenia SQL Server (wspólna baza Api i Workera w testach komunikatów).</summary>
    public string SqlConnectionString => _sql.GetConnectionString();

    /// <summary>Łańcuch połączenia RabbitMQ (<c>ConnectionStrings:RabbitMq</c>).</summary>
    public string BrokerConnectionString => $"amqp://{BrokerUser}:{BrokerPassword}@{_broker.Hostname}:{_brokerPort}/";

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _meilisearch.StartAsync(), _broker.StartAsync());

        var meilisearchUrl = $"http://{_meilisearch.Hostname}:{_meilisearch.GetMappedPublicPort(MeilisearchPort)}";
        MeilisearchUrl = meilisearchUrl;
        _engine = new MeilisearchClient(meilisearchUrl, MeilisearchKey);

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            UseServiceSettings(builder);
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("Auth:Audiences:0", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
            // Komendy systemowe (konsumenci Workera) test wysyła z zakresu Api, który przyjął tożsamość systemową.
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped<TestWorkerIdentity>();
                services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<TestWorkerIdentity>().IsSystem
                    ? new SystemCurrentUser()
                    : ActivatorUtilities.CreateInstance<HttpCurrentUser>(sp));
            });
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>().Database.MigrateAsync();
        await WaitUntilHealthyAsync(Factory);
    }

    /// <summary>Czeka, aż pełny raport <c>/health</c> hosta jest zdrowy (baza, Meilisearch, magistrala połączona z brokerem).</summary>
    public static Task WaitUntilHealthyAsync<TEntryPoint>(WebApplicationFactory<TEntryPoint> host) where TEntryPoint : class
        => Messaging.Eventually.ThatAsync(async () =>
        {
            using var client = host.CreateClient();
            using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);
            return response.IsSuccessStatusCode;
        }, TimeSpan.FromSeconds(90), "host zdrowy (/health)");

    /// <summary>Połączenia z kontenerami tej fixture (baza, Meilisearch, broker) — te same dla Api i Workera.</summary>
    public void UseServiceSettings(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Materials", SqlConnectionString);
        builder.UseSetting("ConnectionStrings:RabbitMq", BrokerConnectionString);
        builder.UseSetting("Meilisearch:Url", MeilisearchUrl);
        builder.UseSetting("Meilisearch:ApiKey", MeilisearchKey);
        builder.UseSetting("Meilisearch:IndexPrefix", IndexPrefix);
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        await _meilisearch.DisposeAsync();
        await _broker.DisposeAsync();
        await _sql.DisposeAsync();
    }

    /// <summary>Połączenie z brokerem dla klientów testowych (sondy, publikacja jak z innego serwisu).</summary>
    public RabbitMQ.Client.ConnectionFactory BrokerConnection() => new()
    {
        HostName = _broker.Hostname, Port = _brokerPort, UserName = BrokerUser, Password = BrokerPassword,
    };

    public Task StopBrokerAsync() => _broker.StopAsync();

    /// <summary>Kolejki brokera z typem i argumentami (<c>rabbitmqctl list_queues</c>), np. do sprawdzenia single active consumer.</summary>
    public async Task<string> BrokerQueuesAsync()
    {
        var result = await _broker.ExecAsync(["rabbitmqctl", "list_queues", "--quiet", "name", "type", "arguments"], TestContext.Current.CancellationToken);
        return result.Stdout + result.Stderr;
    }

    public Task StartBrokerAsync() => _broker.StartAsync();

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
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

    /// <summary>
    /// Robi to, co konsumenci indeksowania w Workerze: dla każdego zdarzenia <c>ContentPublished</c>/<c>ContentWithdrawn</c>
    /// z outboxa, którego ta fixture jeszcze nie obsłużyła, wysyła <see cref="RefreshSearchDocument"/> jako system (w kolejności
    /// zapisu). Zwraca liczbę obsłużonych zdarzeń.
    /// </summary>
    public async Task<int> IndexPendingAsync()
    {
        var rows = await WithWriteModelAsync(db => db.Set<OutboxRow>().AsNoTracking()
            .Where(m => m.SequenceNumber > _indexedThrough).OrderBy(m => m.SequenceNumber).ToListAsync(TestContext.Current.CancellationToken));
        var indexed = 0;
        foreach (var row in rows)
        {
            _indexedThrough = row.SequenceNumber;
            if (TypeOf(row) is not (nameof(ContentPublished) or nameof(ContentWithdrawn)))
                continue;
            var body = Body(row);
            var refresh = new RefreshSearchDocument(body.GetProperty("contentId").GetGuid(), body.GetProperty("language").GetString()!);
            (await SendAsSystemAsync(refresh)).IsSuccess.Should().BeTrue();
            indexed++;
        }

        return indexed;
    }

    /// <summary>Wysyła komendę tak, jak konsument Workera: z zakresu z tożsamością systemową (domyślnie na wspólnym hoście).</summary>
    public async Task<T> SendAsSystemAsync<T>(IRequest<T> request, WebApplicationFactory<Program>? host = null)
    {
        await using var scope = (host ?? Factory).Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TestWorkerIdentity>().UseSystem();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Zdarzenia typu <typeparamref name="T"/> zapisane do outboxa, w kolejności zapisu.</summary>
    public async Task<List<T>> OutboxAsync<T>() where T : class
        => [.. (await OutboxAsync(typeof(T).Name)).Select(m => m.Deserialize<T>(JsonSerializerOptions.Web)!)];

    /// <summary>Treść (JSON kontraktu) zdarzeń o nazwie typu <paramref name="type"/> zapisanych do outboxa, w kolejności zapisu.</summary>
    public async Task<List<JsonElement>> OutboxAsync(string type)
    {
        var rows = await WithWriteModelAsync(db => db.Set<OutboxRow>().AsNoTracking().OrderBy(m => m.SequenceNumber)
            .ToListAsync(TestContext.Current.CancellationToken));
        return [.. rows.Where(r => TypeOf(r) == type).Select(Body)];
    }

    /// <summary>Liczba wiadomości w outboxie.</summary>
    public Task<int> OutboxCountAsync() => WithWriteModelAsync(db => db.Set<OutboxRow>().CountAsync(TestContext.Current.CancellationToken));

    /// <summary>Nazwa kontraktu z typu wiadomości koperty (<c>urn:message:Materials.Contracts:X</c>).</summary>
    private static string TypeOf(OutboxRow row) => row.MessageType.Split(';')[0].Split(':')[^1];

    private static JsonElement Body(OutboxRow row) => JsonDocument.Parse(row.Body).RootElement.GetProperty("message").Clone();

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
    /// (indeksy i ich ustawienia zostają). Czyszczenie przegrane w zakleszczeniu z pracującym Workerem (testy komunikatów)
    /// jest powtarzane.
    /// </summary>
    public async Task ResetAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = Factory.Services.CreateAsyncScope();
                await ClearAsync(scope.ServiceProvider.GetRequiredService<MaterialsWriteDbContext>());
                break;
            }
            catch (SqlException e) when (e.Number == 1205 && attempt < 5)
            {
            }
        }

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
