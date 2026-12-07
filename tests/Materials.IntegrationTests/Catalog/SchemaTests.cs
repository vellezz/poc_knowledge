using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class SchemaTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly string[] ExpectedTables =
    [
        "contx_content", "covex_content_version", "cvexp_content_version_experience", "cvtag_content_version_tag",
        "tagxx_tag", "termx_term", "persx_person", "cvper_content_version_person", "cvsrc_content_version_source",
        "cvfol_content_version_follow_up", "cvref_content_version_reference", "cvmed_content_version_media",
        "cvchk_content_version_checklist_item",
        "courx_course", "cuvex_course_version", "cuexp_course_version_experience", "cutag_course_version_tag",
        "cumod_course_module", "lesso_lesson", "curef_course_version_reference", "cumed_course_version_media",
        "cvlog_content_version_workflow_log", "culog_course_version_workflow_log",
        "exper_experience", "langu_language",
    ];

    private static readonly string[] MessagingTables = ["InboxState", "OutboxMessage", "OutboxState"];

    private static readonly string[] LibraryTables =
    [
        "favor_favorite", "ucsta_user_content_state", "ucpos_user_content_position", "enrol_enrollment", "blkst_block_state",
        "crate_content_rating", "pcevt_processed_client_event", "uqcom_user_quiz_completion",
    ];

    private static readonly string[] WriteOnlyTables = ["lrner_learner"];

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Migration_creates_all_tables_in_the_materials_schema()
    {
        var tables = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT TABLE_NAME AS Value FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'materials' AND TABLE_TYPE = 'BASE TABLE'")
            .ToListAsync(TestContext.Current.CancellationToken));

        tables.Should().Contain(ExpectedTables);
        tables.Where(t => !t.StartsWith("__")).Should().BeEquivalentTo([.. ExpectedTables, .. LibraryTables, .. WriteOnlyTables, .. MessagingTables]);
    }

    [Fact]
    public async Task A_second_published_version_for_the_same_content_and_language_is_rejected()
    {
        var contentId = await SeedContentAsync("two-published");

        await fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 1, VersionState.Published);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var act = () => fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 2, VersionState.Published);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Published_versions_in_different_languages_or_other_states_are_allowed()
    {
        var contentId = await SeedContentAsync("many-versions");

        await fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 1, VersionState.Published);
            NewVersion(db, contentId, "en", 1, VersionState.Published);
            NewVersion(db, contentId, "pl", 2, VersionState.Draft);
            NewVersion(db, contentId, "pl", 3, VersionState.Withdrawn);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var count = await fixture.WithTestDbAsync(db => db.ContentVersions.CountAsync(v => v.ContentId == contentId, TestContext.Current.CancellationToken));
        count.Should().Be(4);
    }

    [Fact]
    public async Task Slug_is_unique()
    {
        await SeedContentAsync("same-slug");

        var act = () => SeedContentAsync("same-slug");

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Content_language_and_version_number_are_unique()
    {
        var contentId = await SeedContentAsync("version-no");
        await fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 1, VersionState.Draft);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var act = () => fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 1, VersionState.Draft);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        await act.Should().ThrowAsync<DbUpdateException>();

        await fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "en", 1, VersionState.Draft);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
    }

    [Fact]
    public async Task Tag_person_and_term_are_unique_per_code_and_language()
    {
        await fixture.WithTestDbAsync(async db =>
        {
            db.Seed<Tag>(new { Code = "sleep", Language = "pl", Name = "sen" });
            db.Seed<Person>(new { Code = "kowalski", Language = "pl", Name = "Jan Kowalski" });
            db.Seed<Term>(new { Code = "rem", Language = "pl", Name = "REM", Definition = "faza snu" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await fixture.WithTestDbAsync(async db =>
        {
            db.Seed<Tag>(new { Code = "sleep", Language = "en", Name = "sleep" });
            db.Seed<Person>(new { Code = "kowalski", Language = "en", Name = "John Kowalski" });
            db.Seed<Term>(new { Code = "rem", Language = "en", Name = "REM", Definition = "sleep phase" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var duplicates = new Action<MaterialsDbContext>[]
        {
            db => db.Seed<Tag>(new { Code = "sleep", Language = "pl", Name = "drugi" }),
            db => db.Seed<Person>(new { Code = "kowalski", Language = "pl", Name = "Drugi" }),
            db => db.Seed<Term>(new { Code = "rem", Language = "pl", Name = "REM", Definition = "druga" }),
        };
        foreach (var add in duplicates)
        {
            var act = () => fixture.WithTestDbAsync(async db =>
            {
                add(db);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });
            await act.Should().ThrowAsync<DbUpdateException>();
        }
    }

    [Fact]
    public async Task Saving_a_version_with_a_stale_row_version_throws_a_concurrency_exception()
    {
        var contentId = await SeedContentAsync("concurrency");
        var versionId = await fixture.WithTestDbAsync(async db =>
        {
            var version = NewVersion(db, contentId, "pl", 1, VersionState.Draft);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            return version.Id;
        });

        await using var firstDb = fixture.CreateTestDb();
        await using var secondDb = fixture.CreateTestDb();
        var a = await firstDb.ContentVersions.SingleAsync(v => v.Id == versionId, TestContext.Current.CancellationToken);
        var b = await secondDb.ContentVersions.SingleAsync(v => v.Id == versionId, TestContext.Current.CancellationToken);

        firstDb.Entry(a).Property(v => v.Title).CurrentValue = "zmiana A";
        await firstDb.SaveChangesAsync(TestContext.Current.CancellationToken);
        secondDb.Entry(b).Property(v => v.Title).CurrentValue = "zmiana B";

        var act = () => secondDb.SaveChangesAsync(TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Dictionaries_contain_the_seed_entries()
    {
        var languages = await fixture.WithTestDbAsync(db => db.Languages.OrderBy(l => l.Code).ToListAsync(TestContext.Current.CancellationToken));
        var experiences = await fixture.WithTestDbAsync(db => db.Experiences.OrderBy(e => e.Code).ToListAsync(TestContext.Current.CancellationToken));

        languages.Select(l => (l.Code.Value, l.Name, l.Collation.Value)).Should().Equal(
            ("en", "English", "Latin1_General_100_CI_AI"),
            ("pl", "polski", "Polish_100_CI_AI"));
        experiences.Select(e => e.Code.Value).Should().Equal("fizjo", "mental");
    }

    [Fact]
    public async Task ResetAsync_restores_mutated_and_deleted_seed_rows()
    {
        await fixture.WithTestDbAsync(async db =>
        {
            var pl = await db.Languages.SingleAsync(l => l.Code == Lang("pl"), TestContext.Current.CancellationToken);
            db.Entry(pl).Property(l => l.Name).CurrentValue = "zmieniony";
            db.Entry(pl).Property(l => l.Collation).CurrentValue = Collation.Create("Latin1_General_100_CI_AS").Ok();
            db.Experiences.Remove(await db.Experiences.SingleAsync(e => e.Code == Exp("fizjo"), TestContext.Current.CancellationToken));
            db.Seed<Experience>(new { Code = "extra", Name = "Extra" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await fixture.ResetAsync();

        var languages = await fixture.WithTestDbAsync(db => db.Languages.OrderBy(l => l.Code).ToListAsync(TestContext.Current.CancellationToken));
        var experiences = await fixture.WithTestDbAsync(db => db.Experiences.OrderBy(e => e.Code).ToListAsync(TestContext.Current.CancellationToken));
        languages.Select(l => (l.Code.Value, l.Name, l.Collation.Value)).Should().Equal(
            ("en", "English", "Latin1_General_100_CI_AI"),
            ("pl", "polski", "Polish_100_CI_AI"));
        experiences.Select(e => (e.Code.Value, e.Name)).Should().Equal(("fizjo", "Fizjo"), ("mental", "Mental"));
    }

    [Fact]
    public async Task No_foreign_key_leaves_the_materials_schema()
    {
        var model = await fixture.WithTestDbAsync(db => Task.FromResult(db.Model));

        var crossSchema = model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.DeclaringEntityType.GetSchema() != "materials" || fk.PrincipalEntityType.GetSchema() != "materials")
            .ToList();
        crossSchema.Should().BeEmpty();

        var inDatabase = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<int>("""
                SELECT COUNT(*) AS Value FROM sys.foreign_keys fk
                JOIN sys.tables parent ON parent.object_id = fk.parent_object_id
                JOIN sys.tables referenced ON referenced.object_id = fk.referenced_object_id
                WHERE parent.schema_id <> referenced.schema_id
                """)
            .SingleAsync(TestContext.Current.CancellationToken));
        inDatabase.Should().Be(0);
    }

    [Fact]
    public async Task A_reference_needs_exactly_one_of_external_id_and_code()
    {
        var contentId = await SeedContentAsync("references");
        var versionId = await fixture.WithTestDbAsync(async db =>
        {
            var version = NewVersion(db, contentId, "pl", 1, VersionState.Draft);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            return version.Id;
        });

        object Reference(Guid? externalId, string? code) => new
        {
            VersionId = versionId,
            Kind = externalId is null ? ReferenceKind.Term : ReferenceKind.Quiz,
            ExternalId = externalId,
            Code = code,
            Placement = ReferencePlacement.Body,
        };

        await fixture.WithTestDbAsync(async db =>
        {
            db.Seed<VersionReference>(Reference(Guid.NewGuid(), null));
            db.Seed<VersionReference>(Reference(null, "rem"));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        foreach (var invalid in new[] { Reference(null, null), Reference(Guid.NewGuid(), "rem") })
        {
            var act = () => fixture.WithTestDbAsync(async db =>
            {
                db.Seed<VersionReference>(invalid);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });
            await act.Should().ThrowAsync<DbUpdateException>();
        }
    }

    [Fact]
    public async Task A_content_type_outside_the_enum_is_refused_by_the_table()
    {
        var act = () => fixture.WithTestDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO materials.contx_content (contx_id, contx_slug, contx_type, contx_created_at, contx_updated_at) "
            + "VALUES (NEWID(), 'typ-lekcja', 'lesson', SYSUTCDATETIME(), SYSUTCDATETIME())", TestContext.Current.CancellationToken));

        (await act.Should().ThrowAsync<Microsoft.Data.SqlClient.SqlException>()).Which.Message.Should().Contain("CK_contx_contx_type");
    }

    [Fact]
    public async Task Of_a_body_only_the_markdown_and_its_format_version_are_stored()
    {
        var columns = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT COLUMN_NAME AS Value FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = 'materials' AND COLUMN_NAME LIKE '%[_]body[_]%'")
            .ToListAsync(TestContext.Current.CancellationToken));

        columns.Should().BeEquivalentTo("covex_body_markdown", "covex_body_format_version", "cuvex_body_markdown", "cuvex_body_format_version");
    }

    [Fact]
    public async Task Enums_are_stored_as_lowercase_text()
    {
        var contentId = await SeedContentAsync("enum-text");
        await fixture.WithTestDbAsync(async db =>
        {
            NewVersion(db, contentId, "pl", 1, VersionState.InReview);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var stored = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT covex_state AS Value FROM materials.covex_content_version")
            .SingleAsync(TestContext.Current.CancellationToken));
        var type = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT contx_type AS Value FROM materials.contx_content")
            .SingleAsync(TestContext.Current.CancellationToken));

        stored.Should().Be("in_review");
        type.Should().Be("article");
    }

    [Fact]
    public async Task No_column_uses_datetimeoffset_and_every_timestamp_column_is_datetime2()
    {
        var columns = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<ColumnInfo>("""
                SELECT TABLE_NAME AS TableName, COLUMN_NAME AS ColumnName, DATA_TYPE AS DataType
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = 'materials'
                """)
            .ToListAsync(TestContext.Current.CancellationToken));

        columns.Should().NotBeEmpty();
        columns.Where(c => c.DataType == "datetimeoffset").Should().BeEmpty();
        var timestamps = columns.Where(c => c.ColumnName.EndsWith("_at", StringComparison.Ordinal)).ToList();
        timestamps.Should().NotBeEmpty();
        timestamps.Should().OnlyContain(c => c.DataType == (c.ColumnName.EndsWith("_review_due_at", StringComparison.Ordinal) ? "date" : "datetime2"),
            "znaczniki czasu to datetime2 (UTC), a termin przeglądu to date");
    }

    [Fact]
    public async Task A_timestamp_is_stored_as_utc_datetime2_and_read_back_as_the_same_instant_with_zero_offset()
    {
        var written = new DateTimeOffset(2026, 11, 30, 15, 4, 5, TimeSpan.FromHours(2)).AddTicks(1234567);
        var id = await fixture.WithTestDbAsync(async db =>
        {
            var content = db.Seed<Content>(new { Slug = "utc-roundtrip", Type = ContentType.Article, CreatedAt = written, UpdatedAt = written });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            return content.Id;
        });

        var raw = await fixture.WithTestDbAsync(db => db.Database
            .SqlQueryRaw<string>("SELECT CONVERT(varchar(30), contx_created_at, 121) AS Value FROM materials.contx_content")
            .SingleAsync(TestContext.Current.CancellationToken));
        var read = await fixture.WithTestDbAsync(db => db.Contents.AsNoTracking()
            .Where(c => c.Id == id).Select(c => c.CreatedAt).SingleAsync(TestContext.Current.CancellationToken));

        raw.Should().Be("2026-11-30 13:04:05.1234567");
        read.Should().Be(written);
        read.Offset.Should().Be(TimeSpan.Zero);
        read.UtcTicks.Should().Be(written.UtcTicks);
        read.ToString("O", System.Globalization.CultureInfo.InvariantCulture).Should().Be("2026-11-30T13:04:05.1234567+00:00");
    }

    [Fact]
    public async Task Comparison_and_ordering_by_time_run_in_sql_for_a_value_given_with_an_offset()
    {
        var baseTime = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
        await fixture.WithTestDbAsync(async db =>
        {
            foreach (var (slug, minutes) in new[] { ("t-c", 30), ("t-a", 0), ("t-b", 15), ("t-d", 45) })
                db.Seed<Content>(new { Slug = slug, Type = ContentType.Article, CreatedAt = baseTime.AddMinutes(minutes), UpdatedAt = baseTime.AddMinutes(minutes) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var threshold = new DateTimeOffset(2026, 11, 30, 12, 15, 0, TimeSpan.FromHours(2));
        var slugs = await fixture.WithTestDbAsync(db => db.Contents.AsNoTracking()
            .Where(c => c.CreatedAt >= threshold).OrderByDescending(c => c.CreatedAt).Select(c => c.Slug)
            .ToListAsync(TestContext.Current.CancellationToken));

        slugs.Select(s => s.Value).Should().Equal("t-d", "t-c", "t-b");
    }

    private sealed record ColumnInfo(string TableName, string ColumnName, string DataType);

    private async Task<ContentId> SeedContentAsync(string slug)
        => await fixture.WithTestDbAsync(async db =>
        {
            var content = db.Seed<Content>(new { Slug = slug, Type = ContentType.Article, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            return content.Id;
        });

    private static ContentVersion NewVersion(MaterialsDbContext db, ContentId contentId, string language, int versionNo, VersionState state)
        => db.Seed<ContentVersion>(new
        {
            ContentId = contentId,
            Language = language,
            VersionNo = versionNo,
            State = state,
            Title = $"Tytuł {language} {versionNo}",
            Body = new { Markdown = "# Treść", FormatVersion = 0 },
        });
}
