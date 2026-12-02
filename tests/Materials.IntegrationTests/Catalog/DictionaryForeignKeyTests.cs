using System.Net;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Every column holding an experience or language code references the dictionary code (<c>ON DELETE NO ACTION</c>), so the
/// database refuses to remove an entry in use even when the handler's "in use" guard is bypassed.
/// </summary>
[Collection("app")]
public class DictionaryForeignKeyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private const int ForeignKeyViolation = 547;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Each_code_column_has_a_foreign_key_to_the_dictionary_code()
    {
        var keys = await fixture.WithTestDbAsync(db => db.Database.SqlQueryRaw<DictionaryForeignKey>("""
                SELECT fk.name AS Name, OBJECT_NAME(fk.parent_object_id) AS TableName, pc.name AS ColumnName,
                       OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable, rc.name AS ReferencedColumn,
                       fk.delete_referential_action_desc AS OnDelete
                FROM sys.foreign_keys fk
                JOIN sys.foreign_key_columns c ON c.constraint_object_id = fk.object_id
                JOIN sys.columns pc ON pc.object_id = c.parent_object_id AND pc.column_id = c.parent_column_id
                JOIN sys.columns rc ON rc.object_id = c.referenced_object_id AND rc.column_id = c.referenced_column_id
                WHERE OBJECT_NAME(fk.referenced_object_id) IN ('exper_experience', 'langu_language')
                """).ToListAsync(Ct));

        keys.Select(k => (k.Name, k.TableName, k.ColumnName, k.ReferencedTable, k.ReferencedColumn, k.OnDelete)).Should().BeEquivalentTo(
        [
            ("FK_cvexp_exper_code", "cvexp_content_version_experience", "cvexp_experience_code", "exper_experience", "exper_code", "NO_ACTION"),
            ("FK_cuexp_exper_code", "cuexp_course_version_experience", "cuexp_experience_code", "exper_experience", "exper_code", "NO_ACTION"),
            ("FK_covex_langu_code", "covex_content_version", "covex_language", "langu_language", "langu_code", "NO_ACTION"),
            ("FK_cuvex_langu_code", "cuvex_course_version", "cuvex_language", "langu_language", "langu_code", "NO_ACTION"),
            ("FK_ucpos_langu_code", "ucpos_user_content_position", "ucpos_language", "langu_language", "langu_code", "NO_ACTION"),
            ("FK_persx_langu_code", "persx_person", "persx_language", "langu_language", "langu_code", "NO_ACTION"),
            ("FK_tagxx_langu_code", "tagxx_tag", "tagxx_language", "langu_language", "langu_code", "NO_ACTION"),
            ("FK_termx_langu_code", "termx_term", "termx_language", "langu_language", "langu_code", "NO_ACTION"),
        ]);
    }

    [Fact]
    public async Task No_code_property_of_the_write_model_is_left_without_a_foreign_key()
    {
        var model = await fixture.WithWriteModelAsync(db => Task.FromResult(db.Model));

        var unreferenced = model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(ExperienceCode) || p.ClrType == typeof(LanguageCode))
            .Where(p => !p.IsKey() && !p.GetContainingForeignKeys().Any())
            .Select(p => $"{p.DeclaringType.DisplayName()}.{p.Name}");

        unreferenced.Should().BeEmpty();
    }

    [Fact]
    public async Task Deleting_a_dictionary_entry_in_use_is_refused_by_the_database_and_reported_as_in_use_by_the_api()
    {
        await SeedVersionAsync("pl", "mental");

        (await DeleteRawAsync("DELETE FROM [materials].[exper_experience] WHERE [exper_code] = 'mental'")).Should().Be(ForeignKeyViolation);
        (await DeleteRawAsync("DELETE FROM [materials].[langu_language] WHERE [langu_code] = 'pl'")).Should().Be(ForeignKeyViolation);

        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        await (await editor.DeleteAsync($"{Routes.Editorial.Experiences}/mental", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
        await (await editor.DeleteAsync($"{Routes.Editorial.Languages}/pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "in_use");
    }

    [Fact]
    public async Task An_unused_dictionary_entry_can_still_be_deleted()
    {
        (await DeleteRawAsync("DELETE FROM [materials].[exper_experience] WHERE [exper_code] = 'fizjo'")).Should().BeNull();
    }

    /// <returns>The SQL error number, or <c>null</c> when the delete succeeded.</returns>
    private Task<int?> DeleteRawAsync(string sql)
        => fixture.WithTestDbAsync<int?>(async db =>
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync(sql, Ct);
                return null;
            }
            catch (SqlException e)
            {
                return e.Number;
            }
        });

    private Task SeedVersionAsync(string language, string experience)
        => fixture.WithTestDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var content = new ContentRow { Id = Guid.CreateVersion7(), Slug = "fk-test", Type = ContentType.Article, CreatedAt = now, UpdatedAt = now };
            var version = new ContentVersionRow
            {
                Id = Guid.CreateVersion7(), ContentId = content.Id, Language = Lang(language), VersionNo = 1, State = VersionState.Draft,
                Title = "FK", BodyMarkdown = string.Empty, BodyJson = "{}", BodyText = string.Empty, BodyFormatVersion = 1, BodySchemaVersion = 1,
            };
            db.Contents.Add(content);
            db.ContentVersions.Add(version);
            db.ContentVersionExperiences.Add(new ContentVersionExperienceRow { Id = Guid.CreateVersion7(), VersionId = version.Id, ExperienceCode = Exp(experience) });
            await db.SaveChangesAsync(Ct);
        });

    private sealed class DictionaryForeignKey
    {
        public string Name { get; init; } = string.Empty;
        public string TableName { get; init; } = string.Empty;
        public string ColumnName { get; init; } = string.Empty;
        public string ReferencedTable { get; init; } = string.Empty;
        public string ReferencedColumn { get; init; } = string.Empty;
        public string OnDelete { get; init; } = string.Empty;
    }
}
