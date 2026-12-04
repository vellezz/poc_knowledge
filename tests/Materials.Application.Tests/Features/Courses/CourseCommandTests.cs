using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.Courses.DeleteCourse;
using Materials.Application.Features.CourseVersions.CreateCourseVersion;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.CourseVersions.TransitionCourseVersion;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Courses;

namespace Materials.Application.Tests.Features.Courses;

public class CourseCommandTests
{
    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(MaterialsScopes.ContentWrite);

    [Fact]
    public async Task Creating_a_course_adds_it_and_a_taken_slug_is_409()
    {
        var created = await _app.SendAsync(new CreateCourseCommand("kurs"));

        _app.Courses.Items.Should().ContainSingle(c => c.Id.Value == created.Ok());
        (await _app.SendAsync(new CreateCourseCommand("kurs"))).Failure!.Code.Should().Be("slug_taken");
    }

    [Fact]
    public async Task Deleting_a_course_needs_the_delete_scope_and_withdraws_its_publication()
    {
        var course = _app.Course();
        var published = _app.CourseDraft(course, Guid.NewGuid());
        published.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);
        published.Approve(CatalogData.Editor, null, FakeClock.T0);
        CourseLifecycle.Publish(course, published, null, CatalogData.Editor, null, new FakeMarkupProcessor().Process(published.Body.Markdown), [], published.LessonContentIds.ToHashSet(), FakeClock.T0);

        (await _app.SendAsync(new DeleteCourseCommand(course.Id.Value))).Failure!.Code.Should().Be("forbidden");
        _app.WithScopes(MaterialsScopes.ContentDelete);
        (await _app.SendAsync(new DeleteCourseCommand(Guid.NewGuid()))).Failure!.Code.Should().Be("not_found");
        (await _app.SendAsync(new DeleteCourseCommand(course.Id.Value))).IsSuccess.Should().BeTrue();

        (course.IsDeleted, published.State).Should().Be((true, VersionState.Withdrawn));
        published.DomainEvents.OfType<CourseVersionWithdrawn>().Should().ContainSingle();
    }

    [Fact]
    public async Task Creating_a_course_version_adds_a_draft_and_an_open_line_is_409()
    {
        var course = _app.Course();

        var created = await _app.SendAsync(new CreateCourseVersionCommand(course.Id.Value, "pl", null));
        _app.CourseVersions.Items.Should().ContainSingle(v => v.Id.Value == created.Ok().Id);
        (await _app.SendAsync(new CreateCourseVersionCommand(course.Id.Value, "pl", null))).Failure!.Code.Should().Be("open_version_exists");
        (await _app.SendAsync(new CreateCourseVersionCommand(Guid.NewGuid(), "pl", null))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Saving_a_course_draft_revises_its_modules()
    {
        var course = _app.Course();
        var version = _app.CourseDraft(course, Guid.NewGuid());
        var lesson = Guid.NewGuid();

        var result = await _app.SendAsync(new SaveCourseVersionCommand(version.Id.Value, version.RowVersion,
            new SaveCourseVersionInput("Nowy", null, null, null, null, null, false, "Wstęp.", [], [], [new CourseModuleItem("M", [lesson])])));

        result.Ok().BodyMarkdown.Should().Be("Wstęp.");
        (version.Title, version.Body.Markdown, version.LessonContentIds.Single().Value).Should().Be(("Nowy", "Wstęp.", lesson));
        (await _app.SendAsync(new SaveCourseVersionCommand(version.Id.Value, version.RowVersion + 1, new SaveCourseVersionInput("Stary", null, null, null, null, null, false, "Wstęp.", [], [], []))))
            .Failure!.Code.Should().Be("concurrency_conflict");
        version.Title.Should().Be("Nowy");
        (await _app.SendAsync(new SaveCourseVersionCommand(Guid.NewGuid(), 1, new SaveCourseVersionInput("X", null, null, null, null, null, false, "Wstęp.", [], [], []))))
            .Failure!.Code.Should().Be("not_found");
    }

    [Theory]
    [InlineData("submit", VersionState.Draft, VersionState.InReview)]
    [InlineData("approve", VersionState.InReview, VersionState.Approved)]
    [InlineData("send_back", VersionState.Approved, VersionState.Draft)]
    [InlineData("publish", VersionState.Approved, VersionState.Published)]
    [InlineData("withdraw", VersionState.Published, VersionState.Withdrawn)]
    public async Task A_course_transition_carries_out_exactly_the_action_asked_for(string action, VersionState from, VersionState expected)
    {
        _app.WithScopes(MaterialsScopes.ContentReview, MaterialsScopes.ContentPublish);
        var lessonContent = _app.Content("lekcja");
        _app.Draft(lessonContent).In(lessonContent, VersionState.Published);
        var course = _app.Course();
        var version = _app.CourseDraft(course, lessonContent.Id.Value);
        if (from >= VersionState.InReview) version.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);
        if (from >= VersionState.Approved) version.Approve(CatalogData.Editor, null, FakeClock.T0);
        if (from >= VersionState.Published) CourseLifecycle.Publish(course, version, null, CatalogData.Editor, null, new FakeMarkupProcessor().Process(version.Body.Markdown), [], version.LessonContentIds.ToHashSet(), FakeClock.T0);

        var result = await _app.SendAsync(new TransitionCourseVersionCommand(version.Id.Value, action, null));

        result.Failure.Should().BeNull();
        version.State.Should().Be(expected);
    }

    [Fact]
    public async Task An_action_that_does_not_fit_the_state_is_refused_and_not_carried_out_as_another_one()
    {
        _app.WithScopes(MaterialsScopes.ContentReview, MaterialsScopes.ContentPublish);
        var course = _app.Course();
        var approved = _app.CourseDraft(course, Guid.NewGuid());
        approved.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);
        approved.Approve(CatalogData.Editor, null, FakeClock.T0);
        var inReview = _app.CourseDraft(_app.Course("drugi"), Guid.NewGuid());
        inReview.SubmitForReview(CatalogData.Editor, null, FakeClock.T0);

        (await _app.SendAsync(new TransitionCourseVersionCommand(approved.Id.Value, "reject", "Popraw."))).Failure!.Code.Should().Be("invalid_transition");
        (await _app.SendAsync(new TransitionCourseVersionCommand(inReview.Id.Value, "send_back", null))).Failure!.Code.Should().Be("invalid_transition");
        (approved.State, inReview.State).Should().Be((VersionState.Approved, VersionState.InReview));
    }

    [Fact]
    public async Task An_unknown_action_is_422_on_the_action_field()
        => (await _app.SendAsync(new TransitionCourseVersionCommand(Guid.NewGuid(), "gotowe", null))).Failure!.Errors
            .Should().ContainSingle(e => e.Field == "action" && e.Code == "invalid_value");
}
