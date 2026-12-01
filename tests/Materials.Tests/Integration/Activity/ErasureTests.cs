using System.Net;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Materials.Tests.Integration.Activity.ActivityApi;
using static Materials.Tests.Integration.Activity.LibraryApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// RODO: <c>DELETE /internal/users/{userId}/data</c> twardo usuwa wszystkie wiersze użytkownika ze wszystkich tabel
/// Aktywności (sprawdzane po każdej encji modelu EF z właściwością <c>UserId</c>) i jego wiadomości outboxa.
/// </summary>
[Collection("app")]
public class ErasureTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly Guid Quiz = Guid.Parse("0198b000-0000-7000-8000-0000000000ee");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Wszystkie encje modelu Aktywności z właściwością <c>UserId</c> — nowa tabela nie może zostać pominięta.</summary>
    private static List<IEntityType> UserEntities(ActivityDbContext db)
        => [.. db.Model.GetEntityTypes().Where(e => e.FindProperty("UserId") is not null)];

    /// <summary>Liczba wierszy użytkownika w każdej tabeli Aktywności z kolumną użytkownika (nazwy z modelu EF).</summary>
    private Task<Dictionary<string, int>> RowsPerTableAsync(string userId)
        => fixture.WithActivityAsync(async db =>
        {
            var counts = new Dictionary<string, int>();
            foreach (var entity in UserEntities(db))
            {
                var table = entity.GetTableName()!;
                var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
                var column = entity.FindProperty("UserId")!.GetColumnName(store)!;
                var sql = $"SELECT COUNT(*) AS [Value] FROM [{entity.GetSchema()}].[{table}] WHERE [{column}] = @user";
                counts[table] = (await db.Database.SqlQueryRaw<int>(sql, new SqlParameter("@user", userId)).ToListAsync(Ct)).Single();
            }

            return counts;
        });

    private async Task FillAsync(string userId)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var content = await SeedRuleAsync(fixture, $"sen-{suffix}", percent: 50, minSec: null);
        var course = await SeedCourseAsync(fixture, $"kurs-{suffix}", [content.ContentId]);
        using var client = fixture.User(userId);
        await client.PostAsync(
            Opened(content, T0), Progress(content, T0.AddMinutes(1), percent: 60, position: 100, delta: 10),
            Check(content, T0.AddMinutes(2), "l1", "i1", true), Rate(content, T0.AddMinutes(3), 4), Favorite(content, T0.AddMinutes(4)),
            Enroll(course, T0.AddMinutes(5)), LessonOpened(course, course.LessonIds[0], T0.AddMinutes(6)));
        await CompleteQuizAsync(fixture, userId, Quiz, T0.AddMinutes(7));
    }

    [Fact]
    public async Task Erasure_deletes_every_row_of_the_user_in_every_activity_table_and_the_users_outbox_messages()
    {
        await FillAsync("user-1");
        await FillAsync("user-2");
        var before = await RowsPerTableAsync("user-1");
        before.Should().NotBeEmpty();
        before.Values.Should().OnlyContain(n => n > 0, "dane testowe wypełniają każdą tabelę z UserId — inaczej asercja niczego nie dowodzi");
        var otherBefore = await RowsPerTableAsync("user-2");
        (await OutboxOfAsync(fixture, "ContentOpened", "user-1")).Should().NotBeEmpty();
        await fixture.DispatchOnceAsync(); // część wiadomości użytkownika jest już wysłana
        await FillAsync("user-1"); // i część niewysłana
        var outboxBefore = await fixture.WithActivityAsync(db => db.OutboxMessages.CountAsync(m => m.SentAt == null, Ct));
        outboxBefore.Should().BeGreaterThan(0);
        var logs = new Outbox.CapturingLoggerProvider();
        await using var host = fixture.WithServices(s => s.AddSingleton<ILoggerProvider>(logs));
        using var internalClient = fixture.CreateClient(TestIdentity.Internal(), host);

        var response = await internalClient.DeleteAsync("/internal/users/user-1/data", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        (await RowsPerTableAsync("user-1")).Values.Should().OnlyContain(n => n == 0);
        (await RowsPerTableAsync("user-2")).Should().Equal(otherBefore, "dane innego użytkownika nietknięte");
        var payloads = await fixture.WithActivityAsync(db => db.OutboxMessages.AsNoTracking().Select(m => m.Payload).ToListAsync(Ct));
        payloads.Should().NotContain(p => p.Contains("\"userId\":\"user-1\"", StringComparison.Ordinal), "wysłane i niewysłane wiadomości użytkownika usunięte");
        payloads.Should().Contain(p => p.Contains("\"userId\":\"user-2\"", StringComparison.Ordinal));
        logs.Entries.Should().Contain(e => e.Level == LogLevel.Information && e.Category.Contains("UserDataEraser"));
        logs.Entries.Where(e => e.Level >= LogLevel.Information).Should().NotContain(e => e.Message.Contains("user-1"));
    }

    [Fact]
    public async Task Erasure_of_an_unknown_user_is_204_and_repeating_it_is_harmless()
    {
        await FillAsync("user-2");
        var other = await RowsPerTableAsync("user-2");
        using var internalClient = fixture.CreateClient(TestIdentity.Internal());

        (await internalClient.DeleteAsync("/internal/users/nobody/data", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await internalClient.DeleteAsync("/internal/users/user-2/data", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await internalClient.DeleteAsync("/internal/users/user-2/data", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        other.Values.Should().OnlyContain(n => n > 0);
        (await RowsPerTableAsync("user-2")).Values.Should().OnlyContain(n => n == 0);
    }

    [Fact]
    public async Task After_erasure_the_user_can_start_again_from_scratch()
    {
        await FillAsync("user-1");
        using var internalClient = fixture.CreateClient(TestIdentity.Internal());
        await internalClient.DeleteAsync("/internal/users/user-1/data", Ct);

        using var me = fixture.Me("user-1");
        (await me.GetOkAsync("/v1/me/favorites")).ContentIds().Should().BeEmpty();
        (await me.GetOkAsync("/v1/me/history")).ContentIds().Should().BeEmpty();
        (await me.GetOkAsync("/v1/me/courses")).GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task A_deadlock_victim_erasure_is_retried_and_succeeds()
    {
        await FillAsync("user-1");
        var deadlock = new FailFirstDeletes(1);
        await using var host = fixture.WithActivityInterceptor(deadlock);
        using var internalClient = fixture.CreateClient(TestIdentity.Internal(), host);

        var response = await internalClient.DeleteAsync("/internal/users/user-1/data", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        deadlock.Thrown.Should().Be(1);
        (await RowsPerTableAsync("user-1")).Values.Should().OnlyContain(n => n == 0);
    }

    [Fact]
    public async Task An_erasure_that_keeps_losing_to_deadlocks_is_503_retry_later_and_changes_nothing()
    {
        await FillAsync("user-1");
        var before = await RowsPerTableAsync("user-1");
        var deadlock = new FailFirstDeletes(int.MaxValue);
        await using var host = fixture.WithActivityInterceptor(deadlock);
        using var internalClient = fixture.CreateClient(TestIdentity.Internal(), host);

        var response = await internalClient.DeleteAsync("/internal/users/user-1/data", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
        response.Headers.RetryAfter?.Delta.Should().Be(TimeSpan.FromSeconds(1));
        deadlock.Thrown.Should().Be(5, "ograniczona liczba prób");
        (await RowsPerTableAsync("user-1")).Should().Equal(before, "każda próba wycofana w całości");
    }

    [Fact]
    public async Task Only_an_internal_token_may_erase()
    {
        await FillAsync("user-1");
        using var reader = fixture.Me("user-1");
        using var panel = fixture.CreateClient(TestIdentity.Admin("operator"));
        using var anonymous = fixture.CreateAnonymousClient();

        await (await reader.DeleteAsync("/internal/users/user-1/data", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await panel.DeleteAsync("/internal/users/user-1/data", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await anonymous.DeleteAsync("/internal/users/user-1/data", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");

        (await RowsPerTableAsync("user-1")).Values.Should().OnlyContain(n => n > 0);
    }
}

/// <summary>Pierwsze <c>count</c> poleceń <c>DELETE</c> hosta kończy błędem „ofiara zakleszczenia” (1205).</summary>
internal sealed class FailFirstDeletes(int count) : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
{
    private int _thrown;

    public int Thrown => Volatile.Read(ref _thrown);

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> NonQueryExecutingAsync(
        System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.StartsWith("DELETE", StringComparison.Ordinal) && Volatile.Read(ref _thrown) < count)
        {
            Interlocked.Increment(ref _thrown);
            throw SqlExceptionFactory.Create(SqlExceptionFactory.Deadlock);
        }

        return ValueTask.FromResult(result);
    }
}
