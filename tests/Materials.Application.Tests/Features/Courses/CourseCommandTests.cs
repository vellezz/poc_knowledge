using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.Courses.DeleteCourse;
using Materials.Application.Features.CourseVersions.CreateCourseVersion;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.CourseVersions.TransitionCourseVersion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions.Events;

namespace Materials.Application.Tests.Features.Courses;

/// <summary>Handlery przypadków użycia kursów i wersji kursów na atrapach.</summary>
public class CourseCommandTests
{
    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(MaterialsScopes.ContentRead, MaterialsScopes.ContentWrite);

    [Fact]
    public async Task Creating_a_course_adds_it_and_a_taken_slug_is_409()
    {
        var created = await _app.SendAsync(new CreateCourse("kurs"));

        _app.Courses.Items.Should().ContainSingle(c => c.Id.Value == created.Value);
        (await _app.SendAsync(new CreateCourse("kurs"))).Failure!.Code.Should().Be("slug_taken");
    }

    [Fact]
    public async Task Deleting_a_course_needs_the_delete_scope_and_withdraws_its_publication()
    {
        var course = _app.Course();
        var published = _app.CourseDraft(course, Guid.NewGuid());
        published.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);
        published.Approve(CatalogData.Editor, null, FakeClock.T0);
        published.Publish(course, null, CatalogData.Editor, null, published.LessonContentIds.ToHashSet(), FakeClock.T0);

        (await _app.SendAsync(new DeleteCourse(course.Id.Value))).Failure!.Code.Should().Be("forbidden");
        _app.WithScopes(MaterialsScopes.ContentDelete);
        (await _app.SendAsync(new DeleteCourse(Guid.NewGuid()))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new DeleteCourse(course.Id.Value))).IsSuccess.Should().BeTrue();

        (course.IsDeleted, published.State).Should().Be((true, VersionState.Withdrawn));
        course.DomainEvents.OfType<CourseVersionWithdrawn>().Should().ContainSingle();
    }

    [Fact]
    public async Task Creating_a_course_version_adds_a_draft_and_an_open_line_is_409()
    {
        var course = _app.Course();

        var created = await _app.SendAsync(new CreateCourseVersion(course.Id.Value, LangParam("pl"), null));
        _app.CourseVersions.Items.Should().ContainSingle(v => v.Id.Value == created.Value);
        (await _app.SendAsync(new CreateCourseVersion(course.Id.Value, LangParam("pl"), null))).Failure!.Code.Should().Be("open_version_exists");
        (await _app.SendAsync(new CreateCourseVersion(Guid.NewGuid(), LangParam("pl"), null))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Saving_a_course_draft_revises_its_modules()
    {
        var course = _app.Course();
        var version = _app.CourseDraft(course, Guid.NewGuid());
        var lesson = Guid.NewGuid();

        var result = await _app.SendAsync(new SaveCourseVersion(version.Id.Value, version.RowVersion,
            new SaveCourseVersionCommand("Nowy", null, null, null, null, null, false, [], [], [new CourseModuleItem("M", [lesson])])));

        result.IsSuccess.Should().BeTrue();
        (version.Title, version.LessonContentIds.Single()).Should().Be(("Nowy", lesson));
        (await _app.SendAsync(new SaveCourseVersion(Guid.NewGuid(), [1], new SaveCourseVersionCommand("X", null, null, null, null, null, false, [], [], []))))
            .Failure!.Code.Should().Be("not_found");
    }

    [Theory]
    [InlineData("in_review", VersionState.Draft, VersionState.InReview)]
    [InlineData("approved", VersionState.InReview, VersionState.Approved)]
    [InlineData("draft", VersionState.Approved, VersionState.Draft)]
    [InlineData("published", VersionState.Approved, VersionState.Published)]
    [InlineData("withdrawn", VersionState.Published, VersionState.Withdrawn)]
    public async Task A_course_transition_maps_the_target_state_to_its_intention(string to, VersionState from, VersionState expected)
    {
        _app.WithScopes(MaterialsScopes.ContentReview, MaterialsScopes.ContentPublish);
        var lessonContent = _app.Content("lekcja");
        _app.Draft(lessonContent).In(lessonContent, VersionState.Published);
        var course = _app.Course();
        var version = _app.CourseDraft(course, lessonContent.Id.Value);
        if (from >= VersionState.InReview) version.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);
        if (from >= VersionState.Approved) version.Approve(CatalogData.Editor, null, FakeClock.T0);
        if (from >= VersionState.Published) version.Publish(course, null, CatalogData.Editor, null, version.LessonContentIds.ToHashSet(), FakeClock.T0);

        var result = await _app.SendAsync(new TransitionCourseVersion(version.Id.Value, to, null));

        result.Failure.Should().BeNull();
        version.State.Should().Be(expected);
    }

    [Fact]
    public async Task An_unknown_target_state_is_422_on_the_to_field()
        => (await _app.SendAsync(new TransitionCourseVersion(Guid.NewGuid(), "gotowe", null))).Failure!.Errors
            .Should().ContainSingle(e => e.Field == "to" && e.Code == "invalid_value");
}
