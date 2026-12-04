using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using ContentType = Materials.Domain.Common.ContentType;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests;

internal static class CatalogSamples
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    public static readonly LanguageCode Pl = Lang("pl");
    public static readonly LanguageCode En = Lang("en");
    public static readonly EditorialActor Operator = new("operator-1", [EditorialPermission.Write, EditorialPermission.Review, EditorialPermission.Publish, EditorialPermission.Delete]);

    public static readonly Guid Quiz = Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c");
    public static readonly Guid OtherQuiz = Guid.Parse("a81d5e07-2c94-4f3b-8e16-5d0b7a93c4f2");
    public static readonly Guid Media = Guid.Parse("3f2a9c14-7b5e-4d08-9a61-c2e8f0b47d13");

    public static Slug SlugOf(string value) => Slug.Create(value).Ok();

    public static Content NewContent(string slug = "sen") => Content.Create(SlugOf(slug), ContentType.Article, T0);

    public static Course NewCourse(string slug = "kurs") => Course.Create(SlugOf(slug), T0);

    public static ContentVersion Draft(Content content, LanguageCode? language = null, ContentVersion? source = null)
        => Succeeded(content.StartVersion(language ?? Pl, new VersionLine(null, false), source, Processed(source?.Body.Markdown ?? string.Empty), Operator, T0));

    public static CourseVersion Draft(Course course, CourseVersion? source = null, LanguageCode? language = null)
        => Succeeded(course.StartVersion(language ?? Pl, new VersionLine(null, false), source, Operator, T0));

    public static ContentRevisionInput Input(string title = "Tytuł")
        => new(title, null, null, null, null, null, false, null, null, null, false, null, [], [], [], [], [], []);

    public static ContentRevisionInput PublishableInput(string title = "Tytuł")
        => Input(title) with { CompletionPercent = 90, CompletionMinSec = 60, Experiences = ["mental"], Tags = ["sen"] };

    public static ContentRevision Publishable(string title = "Tytuł") => Revision(PublishableInput(title));

    public static ContentRevision Revision(ContentRevisionInput input) => Succeeded(ContentRevision.Create(input));

    public static CourseRevision Revision(CourseRevisionInput input) => Succeeded(CourseRevision.Create(input));

    public static MarkupResult Processed(
        string markdown, IReadOnlyList<MarkupReference>? references = null, IReadOnlyList<MarkupCitation>? citations = null, IReadOnlyList<Guid>? media = null)
        => new(true, [], markdown, "{\"blocks\":[]}", markdown, references ?? [], citations ?? [], media ?? [], []);

    public static MarkupResult Invalid(string markdown)
        => new(false, [new MarkupError("unknown_block", 1, "Nieznany blok.")], markdown, string.Empty, string.Empty, [], [], [], []);

    public static ContentVersion Revised(this ContentVersion version, Content content, ContentRevision revision, MarkupResult markup)
    {
        ShouldSucceed(ContentLifecycle.Revise(content, version, Operator, revision, markup, [], T0));
        return version;
    }

    public static CourseVersion Revised(this CourseVersion version, Course course, CourseRevision revision)
    {
        ShouldSucceed(CourseLifecycle.Revise(course, version, Operator, revision, Processed(string.Empty), [], T0));
        return version;
    }

    public static ContentVersion MoveTo(this ContentVersion version, Content content, VersionState target)
    {
        while (version.State != target)
        {
            ShouldSucceed(version.State switch
            {
                VersionState.Draft => version.SubmitForReview(Operator, null, T0),
                VersionState.InReview => version.Approve(Operator, null, T0),
                VersionState.Approved => ContentLifecycle.Publish(content, version, null, Operator, null, Processed(version.Body.Markdown), [], T0),
                _ => version.Withdraw(content.Slug, Operator, null, T0),
            });
        }

        version.ClearDomainEvents();
        return version;
    }

    public static CourseVersion MoveTo(this CourseVersion version, Course course, VersionState target)
    {
        while (version.State != target)
        {
            ShouldSucceed(version.State switch
            {
                VersionState.Draft => version.SubmitForReview(Operator, null, T0),
                VersionState.InReview => version.Approve(Operator, null, T0),
                VersionState.Approved => CourseLifecycle.Publish(course, version, null, Operator, null, Processed(version.Body.Markdown), [], version.LessonContentIds.ToHashSet(), T0),
                _ => version.Withdraw(course.Slug, Operator, null, T0),
            });
        }

        version.ClearDomainEvents();
        return version;
    }

    public static void ShouldSucceed(Result result) => result.IsSuccess.Should().BeTrue(result.Failure?.Message);

    public static T Succeeded<T>(Result<T> result)
    {
        result.TryGetValue(out var value, out var failure).Should().BeTrue(failure?.Message);
        return value!;
    }
}
