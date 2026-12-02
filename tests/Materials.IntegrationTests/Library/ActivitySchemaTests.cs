using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Tabele biblioteki użytkownika w schemacie <c>materials</c>: klucze naturalne jako indeksy unikalne (D16), CHECK-i, brak kluczy obcych.
/// </summary>
[Collection("app")]
public class ActivitySchemaTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] ExpectedTables =
    [
        "favor_favorite", "ucsta_user_content_state", "ucpos_user_content_position", "enrol_enrollment",
        "blkst_block_state", "crate_content_rating", "pcevt_processed_client_event", "uqcom_user_quiz_completion", "lrner_learner",
    ];

    private static readonly string[] ExpectedUniqueIndexes =
    [
        "UQ_favor_favor_user_id_favor_content_id",
        "UQ_ucsta_ucsta_user_id_ucsta_content_id",
        "UQ_ucpos_ucpos_user_id_ucpos_content_id_ucpos_language",
        "UQ_enrol_enrol_user_id_enrol_course_id",
        "UQ_blkst_blkst_user_id_blkst_content_id_blkst_block_id_blkst_item_id",
        "UQ_crate_crate_user_id_crate_content_id",
        "UQ_pcevt_pcevt_user_id_pcevt_client_event_id",
        "UQ_uqcom_uqcom_user_id_uqcom_quiz_id",
        "UQ_lrner_lrner_user_id",
    ];

    /// <summary>Lista tabel biblioteki jako literał SQL (<c>'favor_favorite', …</c>).</summary>
    private static readonly string TableList = string.Join(", ", ExpectedTables.Select(t => $"'{t}'"));

    private static readonly string UniqueIndexesSql = $"""
        SELECT i.name AS Value FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
        WHERE SCHEMA_NAME(t.schema_id) = 'materials' AND t.name IN ({TableList}) AND i.is_unique = 1 AND i.is_primary_key = 0
        """;

    private static readonly string ForeignKeysSql = $"""
        SELECT COUNT(*) AS Value FROM sys.foreign_keys fk JOIN sys.tables t ON t.object_id = fk.parent_object_id
        WHERE (SCHEMA_NAME(t.schema_id) = 'materials' AND t.name IN ({TableList})) OR fk.referenced_object_id IN
            (SELECT object_id FROM sys.tables WHERE SCHEMA_NAME(schema_id) = 'materials' AND name IN ({TableList}))
        """;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Migration_creates_all_tables_in_the_materials_schema()
    {
        var tables = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT TABLE_NAME AS Value FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'materials' AND TABLE_TYPE = 'BASE TABLE'")
            .ToListAsync(Ct));

        tables.Should().Contain(ExpectedTables);
        tables.Should().Contain("__EFMigrationsHistory");
    }

    [Fact]
    public async Task Natural_keys_are_unique_indexes()
    {
        var unique = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>(UniqueIndexesSql)
            .ToListAsync(Ct));

        unique.Should().BeEquivalentTo(ExpectedUniqueIndexes);
    }

    /// <summary>
    /// The library's foreign keys: one joins rows of a single aggregate (language positions to content progress,
    /// <c>FK_ucpos_ucsta_id</c>), the other keeps the position's language in the language dictionary
    /// (<c>FK_ucpos_langu_code</c>). None points at catalog content or links aggregates.
    /// </summary>
    [Fact]
    public async Task Activity_has_no_foreign_keys_but_the_one_inside_the_progress_aggregate_and_the_language_dictionary()
    {
        var model = await fixture.WithWriteModelAsync(db => Task.FromResult(db.Model.GetEntityTypes()
            .Where(e => ExpectedTables.Contains(e.GetTableName()))
            .SelectMany(e => e.GetForeignKeys().Concat(e.GetReferencingForeignKeys()))
            .Select(fk => fk.GetConstraintName())
            .Distinct()
            .ToList()));
        var inDatabase = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<int>(ForeignKeysSql)
            .SingleAsync(Ct));

        model.Should().BeEquivalentTo("FK_ucpos_ucsta_id", "FK_ucpos_langu_code");
        inDatabase.Should().Be(2);
    }

    [Fact]
    public async Task Catalog_identifiers_and_quiz_ids_are_own_uniqueidentifier_columns()
    {
        var columns = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("""
                SELECT COLUMN_NAME + ':' + DATA_TYPE AS Value FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = 'materials' AND COLUMN_NAME IN
                    ('favor_content_id', 'favor_user_id', 'uqcom_quiz_id', 'ucsta_last_version_id', 'enrol_course_version_id', 'ucsta_first_opened_at')
                """)
            .ToListAsync(Ct));

        columns.Should().BeEquivalentTo(
            "favor_content_id:uniqueidentifier", "favor_user_id:nvarchar", "uqcom_quiz_id:uniqueidentifier",
            "ucsta_last_version_id:uniqueidentifier", "enrol_course_version_id:uniqueidentifier", "ucsta_first_opened_at:datetime2");
    }

    [Fact]
    public async Task Status_is_stored_as_text_and_checks_reject_out_of_range_values()
    {
        await fixture.WithTestDbAsync(async db =>
        {
            db.UserContentStates.Add(State("u-1", progress: 40));
            await db.SaveChangesAsync(Ct);
        });

        var status = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT ucsta_status AS Value FROM materials.ucsta_user_content_state").SingleAsync(Ct));
        status.Should().Be("started");

        await Rejected(db => db.UserContentStates.Add(State("u-2", progress: 101)));
        await Rejected(db => db.ContentRatings.Add(new ContentRatingRow
        {
            Id = Guid.NewGuid(), UserId = "u-1", ContentId = Guid.NewGuid(), Rating = 6, At = ActivityApi.T0,
        }));
        await Rejected(db =>
        {
            var state = State("u-3", progress: 10);
            state.Status = (UserContentStatus)7; // poza CHECK: zapisane jako tekst spoza słownika
            db.UserContentStates.Add(state);
        });
    }

    [Fact]
    public async Task The_natural_key_rejects_a_second_processed_event_with_the_same_client_event_id()
    {
        var id = Guid.NewGuid();
        await fixture.WithTestDbAsync(async db =>
        {
            db.ProcessedClientEvents.Add(new ProcessedClientEventRow { Id = Guid.NewGuid(), UserId = "u-1", ClientEventId = id, ReceivedAt = ActivityApi.T0 });
            db.ProcessedClientEvents.Add(new ProcessedClientEventRow { Id = Guid.NewGuid(), UserId = "u-2", ClientEventId = id, ReceivedAt = ActivityApi.T0 });
            await db.SaveChangesAsync(Ct);
        });

        await Rejected(db => db.ProcessedClientEvents.Add(
            new ProcessedClientEventRow { Id = Guid.NewGuid(), UserId = "u-1", ClientEventId = id, ReceivedAt = ActivityApi.T0 }));
    }

    private Task Rejected(Action<TestDbContext> add)
        => fixture.WithTestDbAsync(async db =>
        {
            add(db);
            var save = () => db.SaveChangesAsync(Ct);
            await save.Should().ThrowAsync<DbUpdateException>();
        });

    private static UserContentStateRow State(string userId, int progress) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, ContentId = Guid.NewGuid(), LastVersionId = Guid.NewGuid(),
        ProgressPercent = progress, Status = UserContentStatus.Started,
        FirstOpenedAt = ActivityApi.T0, LastActivityAt = ActivityApi.T0, ClientUpdatedAt = ActivityApi.T0,
    };
}
