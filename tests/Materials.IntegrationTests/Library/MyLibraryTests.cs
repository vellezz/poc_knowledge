using System.Net;
using System.Text.Json;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.IntegrationTests.Catalog;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Library.LibraryApi;

namespace Materials.IntegrationTests.Library;

[Collection("app")]
public class MyLibraryTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _events = fixture.User("user-1");
    private readonly HttpClient _me = fixture.Me("user-1");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _events.Dispose();
        _me.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Favorites_are_listed_newest_first_with_the_content_summary_and_the_users_state()
    {
        var a = await SeedRuleAsync(fixture, "a", percent: 90, minSec: null);
        var b = await SeedRuleAsync(fixture, "b", percent: 90, minSec: null);
        var c = await SeedRuleAsync(fixture, "c", percent: 90, minSec: null);
        await _events.PostAsync(Favorite(a, T0), Favorite(c, T0.AddMinutes(1)), Favorite(b, T0.AddMinutes(2)),
            Progress(c, T0.AddMinutes(3), percent: 40, position: 300, delta: 25), Rate(c, T0.AddMinutes(4), 5));

        var page = await _me.GetOkAsync(Routes.Me.Favorites);

        page.ContentIds().Should().Equal(b.ContentId, c.ContentId, a.ContentId);
        page.TryGetProperty("nextCursor", out _).Should().BeFalse("jedyna strona");
        var item = page.GetProperty("items")[1];
        item.GetProperty("content").GetProperty("slug").GetString().Should().Be("c");
        item.GetProperty("content").GetProperty("title").GetString().Should().Be("c");
        item.GetProperty("content").GetProperty("versionId").GetGuid().Should().Be(c.VersionId);
        var state = item.GetProperty("state");
        state.GetProperty("status").GetString().Should().Be("started");
        state.GetProperty("progressPercent").GetInt32().Should().Be(40);
        state.GetProperty("position").GetInt32().Should().Be(300);
        state.GetProperty("timeSpentSec").GetInt64().Should().Be(25);
        state.GetProperty("isFavorite").GetBoolean().Should().BeTrue();
        state.GetProperty("rating").GetInt32().Should().Be(5);
        var untouched = page.GetProperty("items")[0].GetProperty("state");
        untouched.GetProperty("status").ValueKind.Should().Be(JsonValueKind.Null, "ulubiony, ale nieotwarty");
        untouched.GetProperty("progressPercent").GetInt32().Should().Be(0);
        untouched.GetProperty("isFavorite").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Favorite_courses_are_listed_with_contents_by_the_time_added_and_each_item_tells_its_kind()
    {
        var content = await SeedRuleAsync(fixture, "material", percent: 90, minSec: null);
        var course = await SeedCourseAsync(fixture, "kurs", [content.ContentId]);
        var fizjo = await SeedCourseAsync(fixture, "kurs-fizjo", [content.ContentId]);
        var later = await SeedCourseAsync(fixture, "kurs-pozniej", [content.ContentId]);
        await _events.PostAsync(CourseFavorite(course, T0), Favorite(content, T0.AddMinutes(1)), CourseFavorite(fizjo, T0.AddMinutes(2)),
            CourseFavorite(later, T0.AddMinutes(3)));
        await fixture.WithTestDbAsync(db => db.Set<CourseExperience>()
            .Where(e => EF.Property<CourseVersionId>(e, "VersionId") == CourseVersionId.From(fizjo.CourseVersionId))
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Code, Exp("fizjo")), Ct));

        var page = await _me.GetOkAsync(Routes.Me.Favorites);

        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("kind").GetString()).Should().Equal("course", "content", "course");
        (items[0].GetProperty("course").GetProperty("id").GetGuid(), items[2].GetProperty("course").GetProperty("id").GetGuid())
            .Should().Be((later.CourseId, course.CourseId), "kurs spoza experience czytelnika jest pominięty");
        var listed = items[2].GetProperty("course");
        (listed.GetProperty("slug").GetString(), listed.GetProperty("courseVersionId").GetGuid(), listed.GetProperty("lessonCount").GetInt32())
            .Should().Be(("kurs", course.CourseVersionId, 1));
        items[2].TryGetProperty("content", out _).Should().BeFalse();
        items[2].TryGetProperty("state", out _).Should().BeFalse();
        items[1].GetProperty("content").GetProperty("id").GetGuid().Should().Be(content.ContentId);
        items[1].GetProperty("state").GetProperty("isFavorite").GetBoolean().Should().BeTrue();

        var walked = new List<string?>();
        var next = $"{Routes.Me.Favorites}?limit=1";
        while (next is not null)
        {
            var one = await _me.GetOkAsync(next);
            walked.AddRange(one.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("kind").GetString()));
            next = one.TryGetProperty("nextCursor", out var cursor) ? $"{Routes.Me.Favorites}?limit=1&cursor={Uri.EscapeDataString(cursor.GetString()!)}" : null;
        }

        walked.Should().Equal("course", "content", "course");
    }

    [Fact]
    public async Task History_lists_started_and_completed_by_latest_activity_and_filters_by_status()
    {
        var a = await SeedRuleAsync(fixture, "a", percent: 90, minSec: null);
        var b = await SeedRuleAsync(fixture, "b", percent: 90, minSec: null);
        var c = await SeedRuleAsync(fixture, "c", percent: 90, minSec: null);
        await _events.PostAsync(Opened(a, T0), Progress(b, T0.AddMinutes(1), percent: 95), Opened(c, T0.AddMinutes(2)), Opened(a, T0.AddMinutes(3)));
        await _events.PostAsync(Favorite(c, T0.AddMinutes(4))); // ulubione nie jest aktywnością w historii

        (await _me.GetOkAsync(Routes.Me.History)).ContentIds().Should().Equal(a.ContentId, c.ContentId, b.ContentId);
        (await _me.GetOkAsync($"{Routes.Me.History}?status=completed")).ContentIds().Should().Equal(b.ContentId);
        (await _me.GetOkAsync($"{Routes.Me.History}?status=started")).ContentIds().Should().Equal(a.ContentId, c.ContentId);
        var completed = (await _me.GetOkAsync($"{Routes.Me.History}?status=completed")).GetProperty("items")[0].GetProperty("state");
        completed.GetProperty("status").GetString().Should().Be("completed");
        completed.GetProperty("completedAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(1));
        await (await _me.GetAsync($"{Routes.Me.History}?status=opened", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    [Fact]
    public async Task Continue_lists_started_not_completed_contents_latest_first_up_to_the_limit()
    {
        var contents = new List<SeededContent>();
        for (var i = 0; i < 4; i++)
            contents.Add(await SeedRuleAsync(fixture, $"m{i}", percent: 90, minSec: null));
        await _events.PostAsync(
            Opened(contents[0], T0), Opened(contents[1], T0.AddMinutes(1)), Progress(contents[2], T0.AddMinutes(2), percent: 100),
            Opened(contents[3], T0.AddMinutes(3)));

        var all = await _me.GetOkAsync(Routes.Me.Continue);
        all.ContentIds().Should().Equal(contents[3].ContentId, contents[1].ContentId, contents[0].ContentId);
        all.TryGetProperty("nextCursor", out _).Should().BeFalse("„kontynuuj” nie ma kursora");
        (await _me.GetOkAsync($"{Routes.Me.Continue}?limit=2")).ContentIds().Should().Equal(contents[3].ContentId, contents[1].ContentId);
        await (await _me.GetAsync($"{Routes.Me.Continue}?limit=51", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        await (await _me.GetAsync($"{Routes.Me.Continue}?limit=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    [Fact]
    public async Task The_state_of_a_content_has_every_field_and_lists_only_done_checklist_items()
    {
        var content = await SeedRuleAsync(fixture, "sen", percent: 50, minSec: null);
        await _events.PostAsync(
            Progress(content, T0, percent: 60, position: 420, delta: 90), Favorite(content, T0.AddMinutes(1)), Rate(content, T0.AddMinutes(2), 4),
            Check(content, T0.AddMinutes(3), "l1", "i1", true), Check(content, T0.AddMinutes(4), "l1", "i2", true),
            Check(content, T0.AddMinutes(5), "l1", "i2", false));

        var state = await _me.GetOkAsync($"{Routes.Me.Contents}/{content.ContentId}/state");

        state.GetProperty("status").GetString().Should().Be("completed");
        state.GetProperty("progressPercent").GetInt32().Should().Be(60);
        state.GetProperty("position").GetInt32().Should().Be(420);
        state.GetProperty("timeSpentSec").GetInt64().Should().Be(90);
        state.GetProperty("completedAt").GetDateTimeOffset().Should().Be(T0);
        state.GetProperty("isFavorite").GetBoolean().Should().BeTrue();
        state.GetProperty("rating").GetInt32().Should().Be(4);
        state.GetProperty("checklistDone").EnumerateArray()
            .Select(i => (i.GetProperty("blockId").GetString(), i.GetProperty("itemId").GetString()))
            .Should().Equal([("l1", "i1")]);
    }

    [Fact]
    public async Task The_state_of_a_visible_untouched_content_is_empty_and_an_invisible_one_is_404()
    {
        var untouched = await SeedRuleAsync(fixture, "nowy", percent: 50, minSec: null);
        var fizjo = await SeedRuleAsync(fixture, "fizjo", percent: 50, minSec: null, experience: "fizjo");

        var state = await _me.GetOkAsync($"{Routes.Me.Contents}/{untouched.ContentId}/state");

        state.GetProperty("status").ValueKind.Should().Be(JsonValueKind.Null);
        state.GetProperty("progressPercent").GetInt32().Should().Be(0);
        state.GetProperty("position").GetInt32().Should().Be(0);
        state.GetProperty("timeSpentSec").GetInt64().Should().Be(0);
        state.GetProperty("isFavorite").GetBoolean().Should().BeFalse();
        state.GetProperty("checklistDone").GetArrayLength().Should().Be(0);
        await (await _me.GetAsync($"{Routes.Me.Contents}/{fizjo.ContentId}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _me.GetAsync($"{Routes.Me.Contents}/{Guid.NewGuid()}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task The_state_of_a_course_tells_whether_it_is_a_favorite_of_the_user_and_an_invisible_one_is_404()
    {
        var content = await SeedRuleAsync(fixture, "material", percent: 90, minSec: null);
        var favorite = await SeedCourseAsync(fixture, "ulubiony", [content.ContentId]);
        var removed = await SeedCourseAsync(fixture, "usuniety-z-ulubionych", [content.ContentId]);
        var untouched = await SeedCourseAsync(fixture, "nowy", [content.ContentId]);
        var fizjo = await SeedCourseAsync(fixture, "kurs-fizjo", [content.ContentId], experience: "fizjo");
        using var other = fixture.User("user-2");
        await other.PostAsync(CourseFavorite(untouched, T0));
        await _events.PostAsync(CourseFavorite(favorite, T0), CourseFavorite(removed, T0), CourseFavorite(removed, T0.AddMinutes(1), added: false));

        (await _me.GetOkAsync($"{Routes.Me.Courses}/{favorite.CourseId}/state")).GetProperty("isFavorite").GetBoolean().Should().BeTrue();
        (await _me.GetOkAsync($"{Routes.Me.Courses}/{removed.CourseId}/state")).GetProperty("isFavorite").GetBoolean().Should().BeFalse();
        (await _me.GetOkAsync($"{Routes.Me.Courses}/{untouched.CourseId}/state")).GetProperty("isFavorite").GetBoolean()
            .Should().BeFalse("ulubiony innego użytkownika");
        await (await _me.GetAsync($"{Routes.Me.Courses}/{fizjo.CourseId}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _me.GetAsync($"{Routes.Me.Courses}/{Guid.NewGuid()}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Lists_show_only_the_requesting_users_rows()
    {
        var content = await SeedRuleAsync(fixture, "sen", percent: 90, minSec: null);
        using var other = fixture.User("user-2");
        await other.PostAsync(Favorite(content, T0), Opened(content, T0));

        (await _me.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().BeEmpty();
        (await _me.GetOkAsync(Routes.Me.History)).ContentIds().Should().BeEmpty();
        (await _me.GetOkAsync(Routes.Me.Continue)).ContentIds().Should().BeEmpty();
        var state = await _me.GetOkAsync($"{Routes.Me.Contents}/{content.ContentId}/state");
        state.GetProperty("isFavorite").GetBoolean().Should().BeFalse();
        state.GetProperty("status").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Paging_favorites_over_filtered_rows_neither_skips_nor_repeats_and_has_no_empty_pages_in_the_middle()
    {
        var contents = new List<SeededContent>();
        for (var i = 0; i < 30; i++)
            contents.Add(await SeedRuleAsync(fixture, $"m{i:00}", percent: 90, minSec: null));
        await _events.PostAsync([.. contents.Select((c, i) => Favorite(c, T0.AddMinutes(i)))]);
        var hidden = contents.Where((_, i) => i >= 18 || i % 3 == 0).ToList();
        foreach (var c in hidden)
            await SetContentStateAsync(fixture, c.VersionId, VersionState.Withdrawn);
        var expected = contents.Except(hidden).Select(c => c.ContentId).Reverse().ToList();

        var pages = await _me.WalkMeAsync($"{Routes.Me.Favorites}?limit=2");

        pages.SelectMany(p => p).Should().Equal(expected);
        pages.SkipLast(1).Should().OnlyContain(p => p.Count == 2, "strona w środku jest pełna mimo odfiltrowanych wierszy");
        pages.Last().Should().NotBeEmpty();
    }

    [Fact]
    public async Task Paging_history_by_latest_activity_walks_every_visible_content_once()
    {
        var contents = new List<SeededContent>();
        for (var i = 0; i < 25; i++)
            contents.Add(await SeedRuleAsync(fixture, $"h{i:00}", percent: 90, minSec: null));
        await _events.PostAsync([.. contents.Select((c, i) => Opened(c, T0.AddSeconds(i % 5)))]); // remisy czasu: rozstrzyga identyfikator
        var hidden = contents.Where((_, i) => i % 4 == 1).ToList();
        foreach (var c in hidden)
            await SetDeletedAsync(fixture, c.ContentId);

        var pages = await _me.WalkMeAsync($"{Routes.Me.History}?limit=3");

        var walked = pages.SelectMany(p => p).ToList();
        walked.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(contents.Except(hidden).Select(c => c.ContentId));
        pages.SkipLast(1).Should().OnlyContain(p => p.Count == 3);
    }

    [Fact]
    public async Task Bad_cursor_and_limit_are_400()
    {
        await (await _me.GetAsync($"{Routes.Me.Favorites}?cursor=xyz", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        await (await _me.GetAsync($"{Routes.Me.History}?cursor=xyz", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_cursor");
        await (await _me.GetAsync($"{Routes.Me.Favorites}?limit=51", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
        (await _me.GetOkAsync($"{Routes.Me.Favorites}?limit=50")).ContentIds().Should().BeEmpty();
    }

    [Fact]
    public async Task Reads_require_a_reader_token_with_sub_and_a_known_language()
    {
        using var panel = fixture.CreateClient(TestIdentity.Admin("operator"));
        using var noSub = fixture.CreateClient(new TestIdentity([TestIdentity.ScopeClaim(TestIdentity.ReaderScopes)], "pl", "mental"));
        using var noLanguage = fixture.CreateClient(TestIdentity.ReaderWith("mental", null, "user-1"));
        using var unknownLanguage = fixture.Me("user-1", language: "de");
        var content = Guid.NewGuid();
        string[] urls = [Routes.Me.Favorites, Routes.Me.History, Routes.Me.Continue, $"{Routes.Me.Contents}/{content}/state", Routes.Me.Courses, $"{Routes.Me.Courses}/{content}"];

        foreach (var url in urls)
        {
            await (await panel.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
            await (await fixture.CreateAnonymousClient().GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            await (await noSub.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
            await (await noLanguage.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
            await (await unknownLanguage.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        }
    }

    [Fact]
    public async Task A_page_of_20_favourites_runs_a_constant_number_of_queries()
    {
        var contents = new List<SeededContent>();
        for (var i = 0; i < 25; i++)
            contents.Add(await SeedRuleAsync(fixture, $"f{i:00}", percent: 90, minSec: null));
        await _events.PostAsync([.. contents.SelectMany((c, i) => new[] { Favorite(c, T0.AddMinutes(i)), Progress(c, T0.AddMinutes(i), percent: 10, position: 5) })]);
        var catalog = new CommandCounter(sql => !LibraryTables.Touches(sql));
        var activity = new CommandCounter(LibraryTables.Touches);
        await using var host = fixture.WithDbInterceptor(catalog).WithDbInterceptor(activity);
        using var client = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), host);

        await client.GetOkAsync(Routes.Me.Favorites); // rozgrzewka
        catalog.Reset();
        activity.Reset();
        var page = await client.GetOkAsync($"{Routes.Me.Favorites}?limit=20");

        page.ContentIds().Should().HaveCount(20);
        catalog.Count.Should().BeLessThanOrEqualTo(3, "język, streszczenia i tagi strony");
        activity.Count.Should().BeLessThanOrEqualTo(6, "strona wierszy i stany pozycji jednym zapytaniem na tabelę");
    }
}
