using System.Text.Json;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Catalog.RaceHarness;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Materials.Tests.Integration.Reader;

/// <summary>
/// Synchronizacja a transakcje w toku: publikacja, której transakcja jest otwarta podczas synchronizacji, nie trafia do
/// niej, a trafia do następnej (od zwróconego tokenu). Na wspólnej bazie (domyślny, blokujący READ COMMITTED) oraz —
/// tylko ten test — na jednorazowej bazie z <c>READ_COMMITTED_SNAPSHOT ON</c>, tworzonej i usuwanej przez test.
/// </summary>
[Collection("app")]
public class SyncIsolationTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static List<Guid> Changed(JsonElement sync) => sync.GetProperty("changed").EnumerateArray().Ids();

    private static List<Guid> Removed(JsonElement sync) => [.. sync.GetProperty("removed").EnumerateArray().Select(e => e.GetGuid())];

    private static string Since(JsonElement sync) => Uri.EscapeDataString(sync.GetProperty("next").GetString()!);

    [Fact]
    public async Task A_publication_still_open_during_a_sync_is_not_in_it_and_is_in_the_next_sync()
    {
        var shared = fixture.Service<IConfiguration>().GetConnectionString("Materials")!;
        (await ScalarAsync(shared, "SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()"))
            .Should().Be(false, "wspólna baza testów zostaje w domyślnym, blokującym READ COMMITTED");

        await OpenPublicationScenarioAsync(shared, host: null);
    }

    [Fact]
    public async Task The_same_holds_on_a_throwaway_database_with_read_committed_snapshot()
    {
        var database = await SnapshotDatabase.CreateAsync(fixture);
        try
        {
            await OpenPublicationScenarioAsync(database.ConnectionString, database.Host);
        }
        finally
        {
            await database.DisposeAsync();
        }

        var master = fixture.Service<IConfiguration>().GetConnectionString("Materials")!;
        (await ScalarAsync(master, "SELECT DB_ID('" + database.Name + "')")).Should().Be(DBNull.Value, "jednorazowa baza jest usuwana po teście");
    }

    private static async Task<object?> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(Ct);
    }

    private async Task OpenPublicationScenarioAsync(string connectionString, WebApplicationFactory<Program>? host)
    {
        using var op = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"), host);
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), host);

        var contentId = await CreateContentAsync(op, "otwarta");
        var versionId = await DraftVersionAsync(op, contentId, Publishable("Otwarta"));
        await TransitionOkAsync(op, versionId, "in_review");
        await TransitionOkAsync(op, versionId, "approved");
        var before = await reader.ReadOkAsync(Routes.Catalog.Sync);

        // Publikacja zatrzymana po wykonaniu zapisów, przed zatwierdzeniem — transakcja otwarta.
        var gate = new PauseBeforeCommit();
        await using var publishHost = host is null ? fixture.WithCatalogInterceptor(gate) : host.WithCatalogInterceptor(gate);
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor", "redaktor-1"), publishHost);
        var publish = Task.Run(() => VersionWorkflow.TransitionAsync(editor, versionId, "published"), Ct);
        await gate.Reached.Task.WaitAsync(GateTimeout, Ct);

        try
        {
            // Synchronizacja w trakcie: publikacja zostaje zwolniona dopiero, gdy synchronizacja ustaliła swój zakres.
            var watermark = new SignalAfterCommand(sql => sql.Contains("MIN_ACTIVE_ROWVERSION", StringComparison.Ordinal));
            await using var syncHost = host is null ? fixture.WithCatalogInterceptor(watermark) : host.WithCatalogInterceptor(watermark);
            using var syncReader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), syncHost);
            var during = Task.Run(() => syncReader.ReadOkAsync($"{Routes.Catalog.Sync}?since={Since(before)}"), Ct);
            await watermark.Reached.Task.WaitAsync(GateTimeout, Ct);

            gate.Release.TrySetResult();
            (await publish.WaitAsync(GateTimeout, Ct)).IsSuccessStatusCode.Should().BeTrue();
            var duringSync = await during.WaitAsync(GateTimeout, Ct);

            Changed(duringSync).Should().NotContain(contentId, "transakcja publikacji była otwarta, gdy synchronizacja ustaliła swój zakres");
            Removed(duringSync).Should().NotContain(contentId);

            var next = await reader.ReadOkAsync($"{Routes.Catalog.Sync}?since={Since(duringSync)}");
            Changed(next).Should().Contain(contentId, "następna synchronizacja od zwróconego tokenu musi dostać zatwierdzoną publikację");
            Changed(await reader.ReadOkAsync($"{Routes.Catalog.Sync}?since={Since(next)}")).Should().NotContain(contentId);
        }
        finally
        {
            // Wstrzymana publikacja nie może zostać zaparkowana, gdy asercja przed zwolnieniem bramki się nie powiedzie.
            gate.Release.TrySetResult();
        }
    }

    /// <summary>
    /// Jednorazowa baza w tym samym kontenerze (unikalna nazwa), zmigrowana, z <c>READ_COMMITTED_SNAPSHOT ON</c> tylko
    /// dla niej, z własnym hostem aplikacji; po teście host jest zwalniany, a baza usuwana. Wspólna baza i wspólny host
    /// zostają w domyślnym READ COMMITTED.
    /// </summary>
    private sealed class SnapshotDatabase : IAsyncDisposable
    {
        private readonly string _masterConnectionString;
        private readonly string _name;

        private SnapshotDatabase(string masterConnectionString, string name, string connectionString, WebApplicationFactory<Program> host)
        {
            _masterConnectionString = masterConnectionString;
            _name = name;
            ConnectionString = connectionString;
            Host = host;
        }

        public string ConnectionString { get; }

        public string Name => _name;

        public WebApplicationFactory<Program> Host { get; }

        public static async Task<SnapshotDatabase> CreateAsync(MaterialsAppFixture fixture)
        {
            var master = fixture.Service<IConfiguration>().GetConnectionString("Materials")!;
            var name = "materials_rcsi_" + Guid.NewGuid().ToString("N")[..12];
            var connectionString = new SqlConnectionStringBuilder(master) { InitialCatalog = name }.ConnectionString;
            var host = fixture.WithConnectionString(connectionString);
            var database = new SnapshotDatabase(master, name, connectionString, host);
            try
            {
                await using (var scope = host.Services.CreateAsyncScope())
                {
                    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(Ct);
                    await scope.ServiceProvider.GetRequiredService<ActivityDbContext>().Database.MigrateAsync(Ct);
                }

                // Z połączenia do master: ROLLBACK IMMEDIATE zrywa sesje tej bazy pozostawione w puli po migracji.
                var enabled = await database.ExecuteOnMasterAsync(
                    "ALTER DATABASE [" + name + "] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE; "
                    + "SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = '" + name + "';");
                enabled.Should().Be(true, "test ma działać na bazie z READ_COMMITTED_SNAPSHOT");
                SqlConnection.ClearAllPools();
                return database;
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
        }

        private Task<object?> ExecuteOnMasterAsync(string sql) => ScalarAsync(_masterConnectionString, sql);

        public async ValueTask DisposeAsync()
        {
            await Host.DisposeAsync();
            SqlConnection.ClearAllPools();
            await ExecuteOnMasterAsync(
                "IF DB_ID('" + _name + "') IS NOT NULL BEGIN "
                + "ALTER DATABASE [" + _name + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [" + _name + "]; END");
        }
    }
}
