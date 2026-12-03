using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;

namespace Materials.Application.Tests.Fakes;

internal static class CatalogData
{
    public static readonly LanguageCode Pl = Lang("pl");

    public static readonly EditorialActor Editor = new("redaktor", Enum.GetValues<EditorialPermission>());

    public static Content Content(this PipelineHarness app, string slug = "sen")
    {
        var content = Domain.Contents.Content.Create(Slug.Create(slug).Ok(), ContentType.Article, FakeClock.T0);
        app.Contents.Add(content);
        return content;
    }

    public static ContentVersion Draft(this PipelineHarness app, Content content, bool publishable = true)
    {
        content.StartVersion(Pl, new VersionLine(null, false), null, new FakeMarkupProcessor().Process("x"), Editor, FakeClock.T0)
            .TryGetValue(out var version, out _).Should().BeTrue();
        if (publishable)
        {
            var revision = ContentRevision.Create(new ContentRevisionInput(
                "T", null, null, null, null, null, false, 90, null, null, false, null, ["mental"], [], [], [], [], [])).Ok();
            version!.Revise(content, Editor, revision, new FakeMarkupProcessor().Process("x"), [], FakeClock.T0).IsSuccess.Should().BeTrue();
        }

        app.Versions.Add(version!);
        version!.ClearDomainEvents();
        return version;
    }

    public static ContentVersion In(this ContentVersion version, Content content, VersionState target)
    {
        while (version.State != target)
        {
            (version.State switch
            {
                VersionState.Draft => version.SubmitForReview(Editor, null, FakeClock.T0),
                VersionState.InReview => version.Approve(Editor, null, FakeClock.T0),
                VersionState.Approved => version.Publish(content, null, Editor, null, new FakeMarkupProcessor().Process("x"), [], FakeClock.T0),
                _ => version.Withdraw(content, Editor, null, FakeClock.T0),
            }).Failure.Should().BeNull();
        }

        version.ClearDomainEvents();
        return version;
    }

    public static Course Course(this PipelineHarness app, string slug = "kurs")
    {
        var course = Domain.Courses.Course.Create(Slug.Create(slug).Ok(), FakeClock.T0);
        app.Courses.Add(course);
        return course;
    }

    public static CourseVersion CourseDraft(this PipelineHarness app, Course course, Guid lesson)
    {
        course.StartVersion(Pl, new VersionLine(null, false), null, Editor, FakeClock.T0).TryGetValue(out var version, out _).Should().BeTrue();
        var revision = CourseRevision.Create(new CourseRevisionInput(
            "Kurs", null, null, null, null, null, false, ["mental"], [], [new ModuleInput("M1", [lesson])])).Ok();
        version!.Revise(course, Editor, revision, [], FakeClock.T0).IsSuccess.Should().BeTrue();
        app.CourseVersions.Add(version);
        version.ClearDomainEvents();
        return version;
    }
}
