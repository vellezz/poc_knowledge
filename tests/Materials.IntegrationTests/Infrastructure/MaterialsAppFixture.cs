using DotNet.Testcontainers.Images;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Contracts;
using Materials.Infrastructure.Persistence;
using MediatR;
using Meilisearch;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using OutboxRow = MassTransit.EntityFrameworkCoreIntegration.OutboxMessage;

namespace Materials.IntegrationTests.Infrastructure;

public sealed class MaterialsAppFixture : IAsyncLifetime
{
    private const int MeilisearchPort = 7700;
    public const string MeilisearchKey = "materials-tests-master-key";
    public const string BrokerUser = "materials";
    public const string BrokerPassword = "materials-tests";

    private readonly int _brokerPort = FreePort();
    private readonly RabbitMqContainer _broker;
    private long _indexedThrough;
    private RabbitMQ.Client.IConnection? _brokerConnection;

    public MaterialsAppFixture()
        => _broker = new RabbitMqBuilder("rabbitmq:4")
            .WithUsername(BrokerUser)
            .WithPassword(BrokerPassword)
            .WithPortBinding(_brokerPort, RabbitMqBuilder.RabbitMqPort)
            .Build();

    public string IndexPrefix { get; } = $"t{Guid.NewGuid():N}"[..9] + "_materials_";

    public string MeilisearchUrl { get; private set; } = string.Empty;

    // SQL Server with the full-text search, so that the panel's search is tested with it as well. The image is built once
    // from docker/mssql-fts and kept; the first build downloads about half a gigabyte.
    private static readonly IFutureDockerImage SqlImage = new ImageFromDockerfileBuilder()
        .WithDockerfileDirectory(CommonDirectoryPath.GetSolutionDirectory(), "docker/mssql-fts")
        .WithName("materials-mssql-fts:2022")
        .WithCleanUp(false)
        .Build();

    private MsSqlContainer _sql = null!;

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

    // A database of its own: the full-text search cannot be used in master, which is where the container starts.
    public string SqlConnectionString => new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = "materials_tests" }.ConnectionString;

    public string BrokerConnectionString => $"amqp://{BrokerUser}:{BrokerPassword}@{_broker.Hostname}:{_brokerPort}/";

    public async ValueTask InitializeAsync()
    {
        await SqlImage.CreateAsync();
        _sql = new MsSqlBuilder(SqlImage.FullName).Build();
        await Task.WhenAll(_sql.StartAsync(), _meilisearch.StartAsync(), _broker.StartAsync());
        // Created here and not by the migrations: a database made by EF reads from snapshots, and production does not.
        await using (var master = new Microsoft.Data.SqlClient.SqlConnection(_sql.GetConnectionString()))
        {
            await master.OpenAsync();
            await using var create = master.CreateCommand();
            create.CommandText = "CREATE DATABASE materials_tests";
            await create.ExecuteNonQueryAsync();
        }

        var meilisearchUrl = $"http://{_meilisearch.Hostname}:{_meilisearch.GetMappedPublicPort(MeilisearchPort)}";
        MeilisearchUrl = meilisearchUrl;
        _engine = new MeilisearchClient(meilisearchUrl, MeilisearchKey);

        _factory = new TestHost<Program>().WithWebHostBuilder(builder =>
        {
            UseServiceSettings(builder);
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("OpenApi:Enabled", "true"); // off unless a deployment turns it on
            builder.UseSetting("Auth:Audiences:0", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MaterialsDbContext>().Database.MigrateAsync();
        await WaitUntilHealthyAsync(Factory);
    }

    public static Task WaitUntilHealthyAsync<TEntryPoint>(WebApplicationFactory<TEntryPoint> host) where TEntryPoint : class
        => Messaging.Eventually.ThatAsync(async () =>
        {
            using var client = host.CreateClient();
            using var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);
            return response.IsSuccessStatusCode;
        }, TimeSpan.FromSeconds(90), "host gotowy (/healthz)");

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
        await CloseBrokerConnectionAsync();
        await _meilisearch.DisposeAsync();
        await _broker.DisposeAsync();
        await _sql.DisposeAsync();
    }

    private RabbitMQ.Client.ConnectionFactory BrokerConnection() => new()
    {
        HostName = _broker.Hostname, Port = _brokerPort, UserName = BrokerUser, Password = BrokerPassword,
    };

    // One connection for everything the tests ask of the broker: a poll every 100 ms would otherwise open a new one each time.
    public async Task<RabbitMQ.Client.IConnection> BrokerAsync()
        => _brokerConnection ??= await BrokerConnection().CreateConnectionAsync(TestContext.Current.CancellationToken);

    public async Task StopBrokerAsync()
    {
        await CloseBrokerConnectionAsync();
        await _broker.StopAsync();
    }

    private async Task CloseBrokerConnectionAsync()
    {
        if (_brokerConnection is not null)
            await _brokerConnection.DisposeAsync();
        _brokerConnection = null;
    }

    public Task StartBrokerAsync() => _broker.StartAsync();

    // Deliveries a consumer holds and has not acknowledged. The channels are asked because they answer for this moment;
    // the counters of a quorum queue are refreshed only every few seconds, and a passive declare tells the ready messages alone.
    public async Task<int> UnacknowledgedDeliveriesAsync()
    {
        var channels = await _broker.ExecAsync(
            ["rabbitmqctl", "list_channels", "--quiet", "--no-table-headers", "messages_unacknowledged"], TestContext.Current.CancellationToken);
        channels.ExitCode.Should().Be(0, channels.Stderr);
        return channels.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Sum(int.Parse);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public HttpClient CreateClient(TestIdentity identity, WebApplicationFactory<Program>? factory = null)
    {
        var client = (factory ?? Factory).CreateDefaultClient(
            new RedirectHandler(), new CookieContainerHandler(), new ReaderParametersHandler(identity.Experience, identity.Language));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.CreateToken());
        return client;
    }

    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    public WebApplicationFactory<Program> WithServices(Action<IServiceCollection> configure)
        => Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(configure));

    public WebApplicationFactory<Program> WithConnectionString(string connectionString)
        => Factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Materials", connectionString));

    public WebApplicationFactory<Program> WithSetting(string key, string value)
        => Factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

    public WebApplicationFactory<Program> Derive(Action<Microsoft.AspNetCore.Hosting.IWebHostBuilder> configure)
        => Factory.WithWebHostBuilder(configure);

    public WebApplicationFactory<Program> WithKestrel()
    {
        var host = Factory.WithWebHostBuilder(_ => { });
        host.UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0)); // a free port; the port of UseKestrel(int) never reached a derived host, it listened on 5000
        host.StartServer();
        return host;
    }

    public static HttpClient CreateKestrelClient(WebApplicationFactory<Program> host, TestIdentity identity)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.CreateToken());
        return client;
    }

    public WebApplicationFactory<Program> WithEnvironment(string environment)
        => Factory.WithWebHostBuilder(builder => Microsoft.AspNetCore.Hosting.HostingAbstractionsWebHostBuilderExtensions.UseEnvironment(builder, environment));

    public Task PauseSearchEngineAsync() => _meilisearch.PauseAsync();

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

    public async Task<int> IndexPendingAsync()
    {
        var rows = await WithTestDbAsync(db => db.Set<OutboxRow>().AsNoTracking()
            .Where(m => m.SequenceNumber > _indexedThrough).OrderBy(m => m.SequenceNumber).ToListAsync(TestContext.Current.CancellationToken));
        if (rows.Count > 0)
            _indexedThrough = rows[^1].SequenceNumber;
        var refreshes = rows
            .Select(row => (Subject: TypeOf(row) switch
            {
                nameof(ContentPublished) or nameof(ContentWithdrawn) => "contentId",
                nameof(CoursePublished) or nameof(CourseWithdrawn) => "courseId",
                _ => null,
            }, Body: Body(row)))
            .Where(message => message.Subject is not null)
            .Select(message => new RefreshSearchDocumentCommand(
                message.Body.GetProperty(message.Subject!).GetGuid(), Lang(message.Body.GetProperty("language").GetString()!)))
            .ToList();

        // Sent together, as the worker's consumers do: a refresh writes the current state whatever the order, and the engine batches what waits in its queue.
        var results = await Task.WhenAll(refreshes.Select(refresh => SendAsSystemAsync(refresh)));
        results.Should().OnlyContain(result => result.IsSuccess);
        return refreshes.Count;
    }

    public async Task<T> SendAsSystemAsync<T>(IRequest<T> request, WebApplicationFactory<Program>? host = null)
    {
        await using var scope = (host ?? Factory).Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, TestContext.Current.CancellationToken);
    }

    public async Task<List<T>> OutboxAsync<T>() where T : class
        => [.. (await OutboxAsync(typeof(T).Name)).Select(m => m.Deserialize<T>(JsonSerializerOptions.Web)!)];

    public async Task<List<JsonElement>> OutboxAsync(string type)
    {
        var rows = await WithTestDbAsync(db => db.Set<OutboxRow>().AsNoTracking().OrderBy(m => m.SequenceNumber)
            .ToListAsync(TestContext.Current.CancellationToken));
        return [.. rows.Where(r => TypeOf(r) == type).Select(Body)];
    }

    public Task<int> OutboxCountAsync() => WithTestDbAsync(db => db.Set<OutboxRow>().CountAsync(TestContext.Current.CancellationToken));

    private static string TypeOf(OutboxRow row) => row.MessageType.Split(';')[0].Split(':')[^1];

    private static JsonElement Body(OutboxRow row) => JsonDocument.Parse(row.Body).RootElement.GetProperty("message").Clone();

    public T Service<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    public AsyncServiceScope CreateScope() => Factory.Services.CreateAsyncScope();

    public async Task WithTestDbAsync(Func<MaterialsDbContext, Task> action)
    {
        await using var db = CreateTestDb();
        await action(db);
    }

    public async Task<T> WithTestDbAsync<T>(Func<MaterialsDbContext, Task<T>> action)
    {
        await using var db = CreateTestDb();
        return await action(db);
    }

    public MaterialsDbContext CreateTestDb() => TestDb.Create(Service<IConfiguration>().GetConnectionString("Materials")!);

    public async Task ResetAsync()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await ClearAsync(scope.ServiceProvider.GetRequiredService<MaterialsDbContext>());
        }

        await ClearSearchAsync();
    }

    public async Task ClearSearchAsync()
    {
        var client = _engine ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");
        var stats = await client.GetStatsAsync();
        foreach (var (uid, index) in stats.Indexes.Where(i => i.Key.StartsWith(IndexPrefix, StringComparison.Ordinal)))
        {
            // An engine task costs tens of milliseconds even when it has nothing to delete, and most tests leave the indexes empty.
            if (index.NumberOfDocuments == 0 && !index.IsIndexing)
                continue;
            var task = await client.Index(uid).DeleteAllDocumentsAsync();
            var done = await client.WaitForTaskAsync(task.TaskUid, timeoutMs: 10_000);
            done.Status.Should().Be(TaskInfoStatus.Succeeded);
        }
    }

    private static async Task ClearAsync(DbContext db)
    {
        var deletes = DeletionOrder(db.GetService<IDesignTimeModel>().Model).Select(entityType =>
        {
            var table = entityType.GetTableName()!;
            var schema = entityType.GetSchema();
            var qualified = schema is null ? $"[{table}]" : $"[{schema}].[{table}]";
            return "DELETE FROM " + qualified + SeedExclusion(entityType);
        });
        await db.Database.ExecuteSqlRawAsync(string.Join(";\n", deletes)); // one round trip for all tables

        foreach (var entityType in DeletionOrder(db.GetService<IDesignTimeModel>().Model))
            await RestoreSeedAsync(db, entityType);
    }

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
