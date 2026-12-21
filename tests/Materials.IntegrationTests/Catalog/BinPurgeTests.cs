using System.Net;
using System.Net.Http.Json;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

// An editor removes for good what is in the bin: the positions named, or the whole bin.
[Collection("app")]
public class BinPurgeTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private sealed record Purged(int Removed, int Kept, List<string> Courses);

    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Only_the_named_ones_of_the_bin_go_with_their_versions()
    {
        var (named, other, living) = ((await CreateDraftAsync(_operator, "wskazany")).ContentId, (await CreateDraftAsync(_operator, "inny")).ContentId, (await CreateDraftAsync(_operator, "zywy")).ContentId);
        var (namedCourse, _, _) = await CreateCourseDraftAsync(_operator);
        var (otherCourse, _, _) = await CreateCourseDraftAsync(_operator);
        foreach (var id in new[] { named, other }) await DeleteAsync(Routes.Editorial.Contents, id);
        foreach (var id in new[] { namedCourse, otherCourse }) await DeleteAsync(Routes.Editorial.Courses, id);

        (await PurgeAsync(Routes.Editorial.Contents, named, living)).Should().BeEquivalentTo(new Purged(1, 0, []), "a living material is not in the bin");
        (await PurgeAsync(Routes.Editorial.Courses, namedCourse)).Should().BeEquivalentTo(new Purged(1, 0, []));

        (await ContentsAsync()).Should().BeEquivalentTo([other, living]);
        (await CoursesAsync()).Should().Equal(otherCourse);
        (await fixture.WithTestDbAsync(db => db.ContentVersions.IgnoreQueryFilters().CountAsync(Ct))).Should().Be(2);
        (await fixture.WithTestDbAsync(db => db.CourseVersions.IgnoreQueryFilters().CountAsync(Ct))).Should().Be(1);
        (await _operator.PostAsync($"{Routes.Editorial.Contents}/{named}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_whole_bin_goes_when_nothing_is_named_but_a_lesson_waits_for_its_course()
    {
        var lesson = await CreateContentAsync(_operator, "lekcja");
        var loose = (await CreateDraftAsync(_operator, "luzny")).ContentId;
        var living = (await CreateDraftAsync(_operator, "zywy")).ContentId;
        var (course, version, rowVersion) = await CreateCourseDraftAsync(_operator);
        await SaveCourseOkAsync(_operator, version, rowVersion, Publishable(Module("Moduł", lesson)));
        await DeleteAsync(Routes.Editorial.Courses, course);
        foreach (var id in new[] { lesson, loose }) await DeleteAsync(Routes.Editorial.Contents, id);

        var first = await PurgeAsync(Routes.Editorial.Contents);
        (first.Removed, first.Kept, first.Courses.Count).Should().Be((1, 1, 1), "a course in the bin may be restored, and it has the material as a lesson");
        (await ContentsAsync()).Should().BeEquivalentTo([lesson, living]);

        (await PurgeAsync(Routes.Editorial.Courses)).Removed.Should().Be(1);
        (await PurgeAsync(Routes.Editorial.Contents)).Should().BeEquivalentTo(new Purged(1, 0, []));
        (await ContentsAsync()).Should().Equal(living);
    }

    [Fact]
    public async Task Without_the_right_to_delete_nothing_is_purged()
    {
        using var reader = fixture.CreateClient(TestIdentity.Admin("author", "autor-7"));
        (await reader.PostAsJsonAsync($"{Routes.Editorial.Contents}/bin/purge", new { ids = (Guid[]?)null }, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task DeleteAsync(string route, Guid id)
        => (await _operator.DeleteAsync($"{route}/{id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    private async Task<Purged> PurgeAsync(string route, params Guid[] ids)
    {
        var response = await _operator.PostAsJsonAsync($"{route}/bin/purge", new { ids = ids.Length == 0 ? null : ids }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Purged>(Ct))!;
    }

    private Task<List<Guid>> ContentsAsync() => fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Select(c => c.Id.Value).ToListAsync(Ct));

    private Task<List<Guid>> CoursesAsync() => fixture.WithTestDbAsync(db => db.Courses.IgnoreQueryFilters().Select(c => c.Id.Value).ToListAsync(Ct));
}
