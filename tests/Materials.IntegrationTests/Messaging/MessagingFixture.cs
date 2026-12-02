using System.Net;
using System.Net.Sockets;
using Materials.Application.Library.Features.Completion;
using Materials.Domain.BuildingBlocks;
using Materials.Api.Health;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Kolekcja „messaging”: własna aplikacja testowa (SQL Server, Meilisearch) i broker RabbitMQ w kontenerze, uruchamiane
/// raz. <see cref="App"/> to host z transportem <c>none</c> (jak w pozostałych testach), <see cref="Host"/> — host na tej
/// samej bazie z <c>Events:Transport = rabbitmq</c>, sondą komendy zaliczenia quizu i szybkimi ponowieniami konsumenta.
/// Broker ma stały port hosta, żeby po zatrzymaniu i ponownym starcie był pod tym samym adresem.
/// </summary>
public sealed class MessagingFixture : IAsyncLifetime
{
    public const string BrokerUser = "materials";
    public const string BrokerPassword = "materials-tests";
    public const int RetryLimit = 3;

    public static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Hojny limit oczekiwania na zdarzenie asynchroniczne (dostarczenie, zmiana stanu brokera).</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    private readonly int _brokerPort = FreePort();
    private readonly RabbitMqContainer _broker;
    private WebApplicationFactory<Program>? _host;

    public MessagingFixture()
        => _broker = new RabbitMqBuilder("rabbitmq:4")
            .WithUsername(BrokerUser)
            .WithPassword(BrokerPassword)
            .WithPortBinding(_brokerPort, RabbitMqBuilder.RabbitMqPort)
            .Build();

    public MaterialsAppFixture App { get; } = new();

    public QuizProbe Quizzes { get; } = new();

    public WebApplicationFactory<Program> Host => _host ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public string BrokerHost => _broker.Hostname;

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(App.InitializeAsync().AsTask(), _broker.StartAsync());

        _host = App.Derive(builder =>
        {
            builder.UseSetting("Events:Transport", EventsOptions.RabbitMqTransport);
            builder.UseSetting("RabbitMq:Host", BrokerHost);
            builder.UseSetting("RabbitMq:Port", _brokerPort.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseSetting("RabbitMq:Username", BrokerUser);
            builder.UseSetting("RabbitMq:Password", BrokerPassword);
            builder.UseSetting("RabbitMq:PublishTimeout", PublishTimeout.ToString());
            builder.UseSetting("RabbitMq:RetryLimit", RetryLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseSetting("RabbitMq:RetryInitialInterval", "00:00:00.100");
            builder.UseSetting("RabbitMq:RetryIntervalIncrement", "00:00:00.100");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(Quizzes);
                services.AddSingleton<IPipelineBehavior<RecordQuizCompletion, Result<Done>>>(Quizzes);
            });
        });

        await WaitUntilHealthyAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
        await App.DisposeAsync();
        await _broker.DisposeAsync();
    }

    /// <summary>Dispatcher outboxa hosta z brokerem (tło wyłączone, przebieg wołany przez test).</summary>
    public OutboxDispatcher Dispatcher => Host.Services.GetRequiredService<OutboxDispatcher>();

    public ConnectionFactory BrokerConnection() => new()
    {
        HostName = BrokerHost, Port = _brokerPort, UserName = BrokerUser, Password = BrokerPassword,
    };

    public Task StopBrokerAsync() => _broker.StopAsync();

    /// <summary>Uruchamia zatrzymany broker i czeka, aż przyjmuje połączenia, a pełny raport zdrowia hosta jest zdrowy (magistrala połączona).</summary>
    public async Task StartBrokerAsync()
    {
        await StartBrokerProcessAsync();
        await WaitUntilHealthyAsync();
    }

    /// <summary>
    /// Jak <see cref="StartBrokerAsync"/>, ale czeka tylko na połączenie magistrali hosta z brokerem (wpis <c>rabbitmq</c>
    /// raportu zdrowia), nie na cały raport — np. gdy Meilisearch jest celowo wstrzymany.
    /// </summary>
    public async Task StartBrokerOnlyAsync()
    {
        await StartBrokerProcessAsync();
        await WaitUntilBusConnectedAsync(Host);
    }

    /// <summary>Czeka, aż magistrala danego hosta (np. pochodnego od <see cref="Host"/>) jest połączona z brokerem.</summary>
    public static Task WaitUntilBusConnectedAsync(WebApplicationFactory<Program> host)
        => Eventually.ThatAsync(async () =>
        {
            using var client = host.CreateClient();
            using var response = await client.GetAsync(HealthEndpoints.All, TestContext.Current.CancellationToken);
            var report = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
            return report.GetProperty("checks").TryGetProperty(Materials.Infrastructure.Messaging.MessagingModule.HealthCheckName, out var bus)
                   && bus.GetString() == "Healthy";
        }, Patience, "magistrala hosta połączona z brokerem");

    private async Task StartBrokerProcessAsync()
    {
        await _broker.StartAsync();
        await Eventually.ThatAsync(async () =>
        {
            try
            {
                await using var connection = await BrokerConnection().CreateConnectionAsync();
                return connection.IsOpen;
            }
            catch (Exception e) when (e is RabbitMQ.Client.Exceptions.BrokerUnreachableException or IOException or SocketException)
            {
                return false;
            }
        }, Patience, "broker przyjmuje połączenia");
    }

    /// <summary>Wstrzymuje kontener brokera (proces zamrożony, połączenia TCP otwarte, ale bez odpowiedzi — także bez potwierdzeń publikacji).</summary>
    public Task PauseBrokerAsync() => _broker.PauseAsync();

    /// <summary>Wznawia wstrzymany broker i czeka, aż pełny raport zdrowia hosta znów jest zdrowy.</summary>
    public async Task UnpauseBrokerAsync()
    {
        await _broker.UnpauseAsync();
        await WaitUntilHealthyAsync();
    }

    public async Task<HttpStatusCode> HealthStatusAsync(string path)
    {
        using var client = Host.CreateClient();
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    /// <summary>Pełny raport <c>/health</c> (SQL Server, Meilisearch, magistrala połączona z brokerem) jest zdrowy.</summary>
    private Task WaitUntilHealthyAsync()
        => Eventually.ThatAsync(async () => await HealthStatusAsync(HealthEndpoints.All) == HttpStatusCode.OK, Patience, "host zdrowy (/health)");

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

[CollectionDefinition("messaging")]
public sealed class MessagingCollection : ICollectionFixture<MessagingFixture>;
