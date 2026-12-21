using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.Search.PruneEditorialSearch;
using Materials.Application.Features.Search.SyncEditorialSearch;
using Materials.Infrastructure.Migrations;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Search.Editorial;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

// The lists of the panel look for text with the engine that is configured; each of them has to find a draft by its words.
[Collection("app")]
public class EditorialSearchTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public async ValueTask DisposeAsync() => await UseAsync(EditorialSearchEngine.Scan);

    [Theory]
    [InlineData(EditorialSearchEngine.Scan)]
    [InlineData(EditorialSearchEngine.Meilisearch)]
    [InlineData(EditorialSearchEngine.FullText)]
    public async Task A_material_and_a_course_are_found_by_the_words_of_a_draft(EditorialSearchEngine engine)
    {
        if (engine == EditorialSearchEngine.FullText && !await FullTextInstalledAsync()) Assert.Skip("Ten SQL Server nie ma wyszukiwania pełnotekstowego.");
        var (sleep, sleepVersion, rowVersion) = await CreateDraftAsync(_operator, "sen");
        await SaveOkAsync(_operator, sleepVersion, rowVersion, Command("Melatonina reguluje rytm dobowy, także nocą.", "Zasypianie bez trudu"));
        var (_, stressVersion, stressRow) = await CreateDraftAsync(_operator, "stres");
        await SaveOkAsync(_operator, stressVersion, stressRow, Command("Oddychaj powoli.", "Napięcie w pracy"));
        var course = await CreateCourseAsync("Kurs spokojnego wieczoru");
        await CreateCourseAsync("Podstawy ruchu");

        await UseAsync(engine);
        if (engine == EditorialSearchEngine.Meilisearch) await SyncAsync();
        if (engine == EditorialSearchEngine.FullText) await FullTextCaughtUpAsync();

        (await FoundAsync(Routes.Editorial.Contents, "melatonina")).Should().Equal(sleep);
        (await FoundAsync(Routes.Editorial.Contents, "zasypianie")).Should().Equal(sleep);
        (await FoundAsync(Routes.Editorial.Contents, "takze noca")).Should().Equal([sleep], "a word typed without Polish marks finds the one written with them");
        // The plain reading of the database looks for the text as it was typed; the indexes look for its words.
        if (engine != EditorialSearchEngine.Scan) (await FoundAsync(Routes.Editorial.Contents, "rytm melat")).Should().Equal([sleep], "every word has to be there, and a word may be unfinished");
        (await FoundAsync(Routes.Editorial.Contents, "melatonina oddychaj")).Should().BeEmpty();
        (await FoundAsync(Routes.Editorial.Contents, "nieobecne")).Should().BeEmpty();
        (await FoundAsync(Routes.Editorial.Courses, "wieczoru")).Should().Equal(course);
        (await GetJsonAsync(_operator, $"{Routes.Editorial.Contents}/counts?q=melatonina")).GetProperty("all").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Without_its_index_the_full_text_engine_says_that_the_search_is_unavailable()
    {
        if (!await FullTextInstalledAsync()) Assert.Skip("Ten SQL Server nie ma wyszukiwania pełnotekstowego.");
        await UseAsync(EditorialSearchEngine.FullText);
        await fixture.WithTestDbAsync(db => db.Database.ExecuteSqlRawAsync(FullTextIndex.Drop, Ct));
        try
        {
            var answer = await _operator.GetAsync($"{Routes.Editorial.Contents}?q=melatonina", Ct);

            answer.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await answer.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString().Should().Be("search_unavailable");
            (await _operator.GetAsync(Routes.Editorial.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK, "a list without text does not need the index");
        }
        finally
        {
            await fixture.WithTestDbAsync(db => db.Database.ExecuteSqlRawAsync(FullTextIndex.Create, Ct));
        }
    }

    [Fact]
    public async Task A_version_that_is_gone_is_taken_out_of_the_index()
    {
        await CreateCourseAsync("Kurs spokojnego wieczoru");
        var gone = await CreateCourseAsync("Podstawy ruchu");
        await UseAsync(EditorialSearchEngine.Meilisearch);
        await SendAsync(new SyncEditorialSearchCommand(0, 0, 200));
        await SendAsync(new PruneEditorialSearchCommand()); // what earlier tests left behind

        await fixture.WithTestDbAsync(db => db.CourseVersions.IgnoreQueryFilters()
            .Where(v => v.CourseId == Materials.Domain.Courses.CourseId.From(gone)).ExecuteDeleteAsync(Ct));

        (await SendAsync(new PruneEditorialSearchCommand())).Should().Be(1);
        (await SendAsync(new PruneEditorialSearchCommand())).Should().Be(0);
        (await FoundAsync(Routes.Editorial.Courses, "wieczoru")).Should().HaveCount(1, "the versions that exist stay");
    }

    private async Task<T> SendAsync<T>(IRequest<Materials.Domain.BuildingBlocks.Result<T>> request)
    {
        await using var scope = fixture.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, Ct);
        result.TryGetValue(out var value, out _).Should().BeTrue();
        return value!;
    }

    private async Task<Guid> CreateCourseAsync(string title)
    {
        var created = await _operator.PostAsJsonAsync(Routes.Editorial.Courses, new { }, Ct);
        var courseId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var added = await _operator.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language = "pl" }, Ct);
        added.StatusCode.Should().Be(HttpStatusCode.Created, await added.Content.ReadAsStringAsync(Ct));
        var version = (await added.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        await fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == Materials.Domain.CourseVersions.CourseVersionId.From(version))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, title), Ct));
        return courseId;
    }

    private async Task<List<Guid>> FoundAsync(string list, string text)
        => [.. (await GetJsonAsync(_operator, $"{list}?q={Uri.EscapeDataString(text)}")).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];

    private async Task UseAsync(EditorialSearchEngine engine)
    {
        await using var scope = fixture.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IOptionsMonitorCache<EditorialSearchOptions>>();
        cache.TryRemove(Options.DefaultName);
        cache.TryAdd(Options.DefaultName, new EditorialSearchOptions { Engine = engine });
    }

    private async Task SyncAsync()
    {
        await using var scope = fixture.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new SyncEditorialSearchCommand(0, 0, 200), Ct);
        result.TryGetValue(out var done, out _).Should().BeTrue();
        done!.Indexed.Should().Be(4);
    }

    private async Task<bool> FullTextInstalledAsync()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MaterialsDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int) AS [Value]").SingleAsync(Ct) == 1;
    }

    // The full-text index follows the table a moment later.
    private async Task FullTextCaughtUpAsync()
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MaterialsDbContext>();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var busy = await db.Database.SqlQuery<int>(
                $"SELECT CAST(ISNULL(SUM(CAST(OBJECTPROPERTYEX(object_id, 'TableFulltextPendingChanges') AS int) + CASE WHEN CAST(OBJECTPROPERTYEX(object_id, 'TableFulltextPopulateStatus') AS int) = 0 THEN 0 ELSE 1 END), 0) AS int) AS [Value] FROM sys.fulltext_indexes").SingleAsync(Ct);
            if (busy == 0) return;
            await Task.Delay(100, Ct);
        }
    }
}
