using System.Net.Http.Headers;
using Media.Infrastructure.Persistence;
using Media.IntegrationTests.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Media.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class MediaAppCollection : ICollectionFixture<MediaAppFixture>
{
    public const string Name = "app";
}

public sealed class MediaAppFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private WebApplicationFactory<Program>? _factory;

    public SeaweedFsFixture Storage { get; } = new();

    public WebApplicationFactory<Program> Factory => _factory ?? throw new InvalidOperationException("Fixture nie została zainicjalizowana.");

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), Storage.InitializeAsync().AsTask());
        _factory = new TestHost<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Media", _sql.GetConnectionString());
            builder.UseSetting("Storage:S3:ServiceUrl", Storage.Options.ServiceUrl);
            builder.UseSetting("Storage:S3:PublicEndpoint", Storage.Options.PublicEndpoint);
            builder.UseSetting("Storage:S3:Bucket", Storage.Options.Bucket);
            builder.UseSetting("Storage:S3:AccessKey", Storage.Options.AccessKey);
            builder.UseSetting("Storage:S3:SecretKey", Storage.Options.SecretKey);
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("OpenApi:Enabled", "true"); // off unless a deployment turns it on
            builder.UseSetting("Auth:Audiences:0", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MediaDbContext>().Database.MigrateAsync();
    }

    public HttpClient Client(params string[] scopes)
    {
        var client = Factory.CreateClient();
        if (scopes.Length > 0) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestIdentity.Token(scopes));
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null) await _factory.DisposeAsync();
        await Storage.DisposeAsync();
        await _sql.DisposeAsync();
    }
}
