using Media.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Media.IntegrationTests.Infrastructure;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString => _sql.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _sql.StartAsync();
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    public MediaDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<MediaDbContext>();
        MediaDbContext.Configure(options, ConnectionString);
        return new MediaDbContext(options.Options);
    }

    public ValueTask DisposeAsync() => _sql.DisposeAsync();
}
