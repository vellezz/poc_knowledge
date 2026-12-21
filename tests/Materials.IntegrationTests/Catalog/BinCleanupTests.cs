using System.Net;
using Materials.Application.Features.Bin.EmptyBin;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

// What has waited in the bin long enough goes for good; the worker asks for it with this command.
[Collection("app")]
public class BinCleanupTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Old_ones_go_with_their_versions_and_the_recent_and_the_living_stay()
    {
        var (old, recent, living) = ((await CreateDraftAsync(_operator, "stary")).ContentId, (await CreateDraftAsync(_operator, "swiezy")).ContentId, (await CreateDraftAsync(_operator, "zywy")).ContentId);
        var (oldCourse, _, _) = await CreateCourseDraftAsync(_operator);
        var (recentCourse, _, _) = await CreateCourseDraftAsync(_operator);
        foreach (var id in new[] { old, recent }) await DeleteAsync(Routes.Editorial.Contents, id);
        foreach (var id in new[] { oldCourse, recentCourse }) await DeleteAsync(Routes.Editorial.Courses, id);
        await DeletedLongAgoAsync(contents: [old, living], courses: [oldCourse]); // a living material does not go however old its last change is

        (await EmptyAsync()).Should().Be(new EmptiedBin(1, 1));
        (await EmptyAsync()).Should().Be(new EmptiedBin(0, 0));

        (await ContentsAsync()).Should().BeEquivalentTo([recent, living]);
        (await CoursesAsync()).Should().Equal(recentCourse);
        (await fixture.WithTestDbAsync(db => db.ContentVersions.IgnoreQueryFilters().CountAsync(Ct))).Should().Be(2);
        (await fixture.WithTestDbAsync(db => db.CourseVersions.IgnoreQueryFilters().CountAsync(Ct))).Should().Be(1);
        (await _operator.PostAsync($"{Routes.Editorial.Contents}/{old}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_material_that_is_a_lesson_waits_until_the_course_that_keeps_it_is_gone()
    {
        var lesson = await CreateContentAsync(_operator, "lekcja");
        var (course, version, rowVersion) = await CreateCourseDraftAsync(_operator);
        await SaveCourseOkAsync(_operator, version, rowVersion, Publishable(Module("Moduł", lesson)));
        await DeleteAsync(Routes.Editorial.Courses, course); // while the course lives, its lesson cannot be deleted at all
        await DeleteAsync(Routes.Editorial.Contents, lesson);
        await DeletedLongAgoAsync(contents: [lesson], courses: []);

        (await EmptyAsync()).Should().Be(new EmptiedBin(0, 0), "a course in the bin may be restored, and it has the material as a lesson");

        await DeletedLongAgoAsync(contents: [], courses: [course]);

        (await EmptyAsync()).Should().Be(new EmptiedBin(1, 1), "the course goes first, in the same round");
        (await ContentsAsync()).Should().BeEmpty();
    }

    private async Task DeleteAsync(string route, Guid id)
        => (await _operator.DeleteAsync($"{route}/{id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    private async Task DeletedLongAgoAsync(Guid[] contents, Guid[] courses)
    {
        var then = DateTimeOffset.UtcNow.AddDays(-31);
        var (contentIds, courseIds) = (contents.Select(ContentId.From).ToList(), courses.Select(CourseId.From).ToList());
        await fixture.WithTestDbAsync(async db =>
        {
            await db.Contents.IgnoreQueryFilters().Where(c => contentIds.Contains(c.Id)).ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, then), Ct);
            await db.Courses.IgnoreQueryFilters().Where(c => courseIds.Contains(c.Id)).ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, then), Ct);
        });
    }

    private async Task<EmptiedBin> EmptyAsync()
    {
        await using var scope = fixture.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new EmptyBinCommand(KeepFor, 100), Ct);
        result.TryGetValue(out var emptied, out _).Should().BeTrue();
        return emptied!;
    }

    private Task<List<Guid>> ContentsAsync() => fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Select(c => c.Id.Value).ToListAsync(Ct));

    private Task<List<Guid>> CoursesAsync() => fixture.WithTestDbAsync(db => db.Courses.IgnoreQueryFilters().Select(c => c.Id.Value).ToListAsync(Ct));
}
