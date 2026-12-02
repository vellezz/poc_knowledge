using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;

namespace Materials.Application.Tests.Fakes;

/// <summary>Agregaty katalogu w atrapach repozytoriów, budowane metodami domeny (stan wyjściowy testów handlerów).</summary>
internal static class CatalogData
{
    public static readonly LanguageCode Pl = LanguageCode.FromTrusted("pl");

    public static readonly EditorialActor Editor = new("redaktor", Enum.GetValues<EditorialPermission>());

    public static Content Content(this PipelineHarness app, string slug = "sen")
    {
        var content = Domain.Contents.Content.Create(Slug.FromTrusted(slug), ContentType.Article, FakeClock.T0);
        app.Contents.Add(content);
        return content;
    }

    /// <summary>Szkic wersji materiału; z <paramref name="publishable"/> ma experience i próg ukończenia (spełnia blokady publikacji).</summary>
    public static ContentVersion Draft(this PipelineHarness app, Content content, bool publishable = true)
    {
        content.StartVersion(Pl, new VersionLine(null, false), null, new FakeMarkupProcessor().Process("x"), Editor, FakeClock.T0)
            .TryGetValue(out var version, out _).Should().BeTrue();
        if (publishable)
        {
            var revision = ContentRevision.Empty with { Title = "T", Experiences = [Exp("mental")], Completion = CompletionRule.FromValidated(90, null) };
            version!.Revise(content, Editor, version.RowVersion, revision, new FakeMarkupProcessor().Process("x"), [], FakeClock.T0).IsSuccess.Should().BeTrue();
        }

        app.Versions.Add(version!);
        version!.ClearDomainEvents();
        return version;
    }

    /// <summary>Przeprowadza wersję materiału redaktorem przez obieg do <paramref name="target"/>.</summary>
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
        var course = Domain.Courses.Course.Create(Slug.FromTrusted(slug), FakeClock.T0);
        app.Courses.Add(course);
        return course;
    }

    /// <summary>Szkic wersji kursu z experience i jednym modułem z lekcją <paramref name="lesson"/>.</summary>
    public static CourseVersion CourseDraft(this PipelineHarness app, Course course, Guid lesson)
    {
        course.StartVersion(Pl, new VersionLine(null, false), null, Editor, FakeClock.T0).TryGetValue(out var version, out _).Should().BeTrue();
        var revision = new CourseRevision("Kurs", null, null, null, null, null, false, [Exp("mental")], [], [new ModulePlan("M1", [ContentId.From(lesson)])]);
        version!.Revise(course, Editor, version.RowVersion, revision, [], FakeClock.T0).IsSuccess.Should().BeTrue();
        app.CourseVersions.Add(version);
        version.ClearDomainEvents();
        return version;
    }
}
