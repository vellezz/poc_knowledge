using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;
using ContentType = Materials.Catalog.Domain.Common.ContentType;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog;

/// <summary>Agregaty katalogu w stanach potrzebnych testom domeny, budowane wyłącznie metodami domeny.</summary>
internal static class CatalogSamples
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    public static readonly LanguageCode Pl = LanguageCode.FromTrusted("pl");
    public static readonly LanguageCode En = LanguageCode.FromTrusted("en");
    public static readonly EditorialActor Operator = new("operator-1", [EditorialPermission.Write, EditorialPermission.Review, EditorialPermission.Publish]);

    public static readonly Guid Quiz = Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c");
    public static readonly Guid OtherQuiz = Guid.Parse("a81d5e07-2c94-4f3b-8e16-5d0b7a93c4f2");
    public static readonly Guid Media = Guid.Parse("3f2a9c14-7b5e-4d08-9a61-c2e8f0b47d13");

    /// <summary>Ścieżka obiegu od szkicu do danego stanu.</summary>
    private static readonly VersionState[] Path = [VersionState.InReview, VersionState.Approved, VersionState.Published, VersionState.Withdrawn];

    public static Slug SlugOf(string value) => Slug.Create(value).Value;

    public static Content NewContent(string slug = "sen") => Content.Create(SlugOf(slug), ContentType.Article, T0);

    public static Course NewCourse(string slug = "kurs") => Course.Create(SlugOf(slug), T0);

    public static ContentVersion Draft(Content content, LanguageCode? language = null, ContentVersion? source = null)
        => ContentVersion.StartDraft(content.Id, language ?? Pl, VersionNo.First, source, "autor-1", T0);

    /// <summary>Dane szkicu spełniające blokady publikacji (experience i próg ukończenia).</summary>
    public static ContentRevision Publishable(string title = "Tytuł") => ContentRevision.Empty with
    {
        Title = title,
        Experiences = ["mental"],
        Tags = ["sen"],
        Completion = CompletionRule.Create(90, 60).Value,
    };

    public static MarkupResult Processed(string markdown)
    {
        var markup = MarkupProcessor.Process(markdown);
        markup.IsValid.Should().BeTrue(string.Join("; ", markup.Errors.Select(e => e.Message)));
        return markup;
    }

    /// <summary>Przeprowadza wersję materiału operatorem do stanu <paramref name="target"/> ścieżką draft → … → withdrawn.</summary>
    public static ContentVersion MoveTo(this ContentVersion version, Content content, VersionState target)
    {
        foreach (var to in Path.TakeWhile(s => version.State != target))
        {
            var moved = to switch
            {
                VersionState.InReview => version.SubmitForReview(Operator, null, T0),
                VersionState.Approved => version.Approve(Operator, null, T0),
                VersionState.Published => version.Publish(content, Operator, null, [], T0),
                _ => version.Withdraw(content, Operator, null, T0),
            };
            moved.IsSuccess.Should().BeTrue(moved.Failure?.Message);
        }

        version.ClearDomainEvents();
        return version;
    }

    /// <summary>Przeprowadza wersję kursu operatorem do stanu <paramref name="target"/> ścieżką draft → … → withdrawn.</summary>
    public static CourseVersion MoveTo(this CourseVersion version, Course course, VersionState target)
    {
        foreach (var to in Path.TakeWhile(s => version.State != target))
        {
            version.ApplyTransition(Step(version.PlanTransition(to, Operator, null)), course, [], T0);
        }

        version.ClearDomainEvents();
        return version;
    }

    public static WorkflowStep Step(Result<WorkflowStep> planned)
    {
        planned.IsSuccess.Should().BeTrue(planned.Failure?.Message);
        return planned.Value;
    }
}
