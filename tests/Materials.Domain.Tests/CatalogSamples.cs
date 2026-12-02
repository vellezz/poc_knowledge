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

/// <summary>Agregaty katalogu w stanach potrzebnych testom domeny, budowane wyłącznie metodami domeny.</summary>
internal static class CatalogSamples
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    public static readonly LanguageCode Pl = LanguageCode.FromTrusted("pl");
    public static readonly LanguageCode En = LanguageCode.FromTrusted("en");
    public static readonly EditorialActor Operator = new("operator-1", [EditorialPermission.Write, EditorialPermission.Review, EditorialPermission.Publish, EditorialPermission.Delete]);

    public static readonly Guid Quiz = Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c");
    public static readonly Guid OtherQuiz = Guid.Parse("a81d5e07-2c94-4f3b-8e16-5d0b7a93c4f2");
    public static readonly Guid Media = Guid.Parse("3f2a9c14-7b5e-4d08-9a61-c2e8f0b47d13");

    public static Slug SlugOf(string value) => Slug.FromTrusted(value);

    public static Content NewContent(string slug = "sen") => Content.Create(SlugOf(slug), ContentType.Article, T0);

    public static Course NewCourse(string slug = "kurs") => Course.Create(SlugOf(slug), T0);

    /// <summary>Nowy szkic materiału w pustej linii (pusty albo kopia <paramref name="source"/>).</summary>
    public static ContentVersion Draft(Content content, LanguageCode? language = null, ContentVersion? source = null)
        => Succeeded(content.StartVersion(language ?? Pl, new VersionLine(null, false), source, Processed(source?.Body.Markdown ?? string.Empty), Operator, T0));

    /// <summary>Nowy szkic kursu w pustej linii (pusty albo kopia <paramref name="source"/>).</summary>
    public static CourseVersion Draft(Course course, CourseVersion? source = null, LanguageCode? language = null)
        => Succeeded(course.StartVersion(language ?? Pl, new VersionLine(null, false), source, Operator, T0));

    /// <summary>Dane szkicu spełniające blokady publikacji (experience i próg ukończenia).</summary>
    public static ContentRevision Publishable(string title = "Tytuł") => ContentRevision.Empty with
    {
        Title = title,
        Experiences = [Exp("mental")],
        Tags = ["sen"],
        Completion = Succeeded(CompletionRule.Create(90, 60)),
    };

    /// <summary>
    /// Wynik procesora treści (portu <see cref="IMarkupProcessor"/>) dla poprawnej treści: domena dostaje go gotowy, więc
    /// testy domeny podają spisy odwołań i mediów wprost (sam parser testują testy infrastruktury).
    /// </summary>
    public static MarkupResult Processed(string markdown, IReadOnlyList<MarkupReference>? references = null, IReadOnlyList<string>? media = null)
        => new(true, [], markdown, "{\"blocks\":[]}", markdown, references ?? [], media ?? [], []);

    /// <summary>Wynik procesora dla treści z błędem składni w pierwszej linii.</summary>
    public static MarkupResult Invalid(string markdown)
        => new(false, [new MarkupError("unknown_block", 1, "Nieznany blok.")], markdown, string.Empty, string.Empty, [], [], []);

    /// <summary>Zapis szkicu operatorem przy bieżącej wersji wiersza, bez nieznanych kodów.</summary>
    public static ContentVersion Revised(this ContentVersion version, Content content, ContentRevision revision, MarkupResult markup)
    {
        ShouldSucceed(version.Revise(content, Operator, version.RowVersion, revision, markup, [], T0));
        return version;
    }

    /// <summary>Zapis szkicu kursu operatorem przy bieżącej wersji wiersza, bez nieznanych kodów.</summary>
    public static CourseVersion Revised(this CourseVersion version, Course course, CourseRevision revision)
    {
        ShouldSucceed(version.Revise(course, Operator, version.RowVersion, revision, [], T0));
        return version;
    }

    /// <summary>Przeprowadza wersję materiału operatorem do stanu <paramref name="target"/> ścieżką draft → … → withdrawn.</summary>
    public static ContentVersion MoveTo(this ContentVersion version, Content content, VersionState target)
    {
        while (version.State != target)
        {
            ShouldSucceed(version.State switch
            {
                VersionState.Draft => version.SubmitForReview(Operator, null, T0),
                VersionState.InReview => version.Approve(Operator, null, T0),
                VersionState.Approved => version.Publish(content, null, Operator, null, Processed(version.Body.Markdown), [], T0),
                _ => version.Withdraw(content, Operator, null, T0),
            });
        }

        version.ClearDomainEvents();
        return version;
    }

    /// <summary>Przeprowadza wersję kursu operatorem do stanu <paramref name="target"/> ścieżką draft → … → withdrawn.</summary>
    public static CourseVersion MoveTo(this CourseVersion version, Course course, VersionState target)
    {
        while (version.State != target)
        {
            ShouldSucceed(version.State switch
            {
                VersionState.Draft => version.SubmitForReview(Operator, null, T0),
                VersionState.InReview => version.Approve(Operator, null, T0),
                VersionState.Approved => version.Publish(course, null, Operator, null, version.LessonContentIds.ToHashSet(), T0),
                _ => version.Withdraw(course, Operator, null, T0),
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
