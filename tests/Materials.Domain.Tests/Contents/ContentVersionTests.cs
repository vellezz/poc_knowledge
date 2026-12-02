using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;
using static Materials.Domain.Tests.CatalogSamples;
using PersonRole = Materials.Domain.Common.PersonRole;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;
using ReferencePlacement = Materials.Domain.Common.ReferencePlacement;
using ReferenceRole = Materials.Domain.Common.ReferenceRole;
using SubjectKind = Materials.Domain.Common.SubjectKind;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Contents;

public class ContentVersionTests
{
    private static readonly string QuizCode = ExternalId.Format(Quiz);
    private static readonly string MediaCode = ExternalId.Format(Media);

    private static string Body => $$"""
        Zobacz [pojęcie](term:melatonina) i [materiał](content:drzemki), źródło [1](cite:z1).

        ![Sypialnia](media:{{MediaCode}})

        :::embed{kind=quiz code={{QuizCode}}}
        :::
        """;

    /// <summary>Spisy, które procesor treści wylicza z <see cref="Body"/> (odwołania w kolejności wystąpienia i media).</summary>
    private static MarkupResult ProcessedBody => Processed(Body,
        [new MarkupReference("term", "melatonina"), new MarkupReference("content", "drzemki"), new MarkupReference("cite", "z1"), new MarkupReference("quiz", QuizCode)],
        [MediaCode]);

    [Fact]
    public void A_new_empty_draft_is_logged_as_created_and_has_the_processed_empty_body()
    {
        var content = NewContent();

        var version = Draft(content);

        version.State.Should().Be(VersionState.Draft);
        (version.Language, version.VersionNo, version.SourceVersionId).Should().Be((Pl, VersionNo.First, (ContentVersionId?)null));
        version.Body.Markdown.Should().BeEmpty();
        version.Body.FormatVersion.Should().Be(MarkupFormat.FormatVersion);
        version.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, null, VersionState.Draft, Operator.UserId, null, T0));
    }

    [Fact]
    public void Revise_replaces_the_fields_and_collections_and_recomputes_references_and_media()
    {
        var content = NewContent();
        var version = Draft(content);
        var revision = Publishable() with
        {
            Persons = [new PersonCredit("kowalski", PersonRole.Author), new PersonCredit("nowak", PersonRole.Reviewer)],
            Sources = [new SourceEntry("z1", "Książka", null, null)],
            FollowUps = [new FollowUpEntry(ReferenceKind.Quiz, OtherQuiz, "Sprawdź się", ReferenceRole.Checks, true)],
            RequiredQuizIds = new HashSet<Guid> { Quiz, OtherQuiz },
        };

        version.Revised(content, revision, ProcessedBody);

        version.Title.Should().Be("Tytuł");
        version.Experiences.Select(e => e.Code).Should().Equal(Exp("mental"));
        version.People.Select(p => (p.Code, p.Role, p.Order)).Should().Equal(("kowalski", PersonRole.Author, 0), ("nowak", PersonRole.Reviewer, 1));
        version.Sources.Should().ContainSingle(s => s.Code == "z1" && s.Order == 0);
        version.FollowUps.Should().ContainSingle(f => f.ExternalId == OtherQuiz && f.Order == 0);
        version.References.Select(r => (r.Kind, r.ExternalId, r.Code, r.Placement, r.Role, r.RequiredForCompletion)).Should().BeEquivalentTo(
        [
            (ReferenceKind.Term, (Guid?)null, "melatonina", ReferencePlacement.Body, (ReferenceRole?)null, false),
            (ReferenceKind.Content, (Guid?)null, "drzemki", ReferencePlacement.Body, (ReferenceRole?)null, false),
            (ReferenceKind.Quiz, (Guid?)Quiz, (string?)null, ReferencePlacement.Body, (ReferenceRole?)ReferenceRole.Checks, true),
            (ReferenceKind.Quiz, (Guid?)OtherQuiz, (string?)null, ReferencePlacement.FollowUp, (ReferenceRole?)ReferenceRole.Checks, true),
        ]);
        version.Media.Select(m => m.MediaId).Should().Equal(Media);
        version.HasCompletionCondition.Should().BeTrue();
        version.DomainEvents.Should().ContainSingle("zapis szkicu nie zmienia stanu");

        version.Revised(content, ContentRevision.Empty with { Title = "Drugi" }, Processed("Sama treść."));

        version.Title.Should().Be("Drugi");
        (version.Experiences.Count, version.People.Count, version.Sources.Count, version.FollowUps.Count, version.References.Count, version.Media.Count)
            .Should().Be((0, 0, 0, 0, 0, 0));
        version.HasCompletionCondition.Should().BeFalse();
    }

    [Fact]
    public void An_invalid_body_or_unknown_codes_are_one_validation_failure_and_change_nothing()
    {
        var content = NewContent();
        var version = Draft(content);
        var unknown = ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'x' nie istnieje w języku 'pl'.");

        var result = version.Revise(content, Operator, version.RowVersion, Publishable(), Invalid(":::nieznany\n:::"), [unknown], T0.AddHours(1));

        result.Failure!.Code.Should().Be("validation_failed");
        result.Failure.Errors.Should().Contain(unknown).And.Contain(e => e.Line != null);
        (version.Title, content.UpdatedAt).Should().Be((string.Empty, T0));
    }

    [Fact]
    public void Only_a_draft_seen_by_the_client_can_be_saved_by_a_writer_and_a_save_marks_the_content_as_changed()
    {
        var content = NewContent();
        var version = Draft(content);
        var reader = new EditorialActor("czytelnik", [EditorialPermission.Review]);

        version.Revise(content, reader, version.RowVersion, Publishable(), Processed("Treść."), [], T0).Failure!.Code.Should().Be("forbidden");
        version.Revise(content, Operator, [1, 2, 3], Publishable(), Processed("Treść."), [], T0).Failure!.Code.Should().Be("concurrency_conflict");
        version.Revise(content, Operator, version.RowVersion, Publishable(), Processed("Treść."), [], T0.AddHours(1)).IsSuccess.Should().BeTrue();
        content.UpdatedAt.Should().Be(T0.AddHours(1));

        version.MoveTo(content, VersionState.InReview);
        version.Revise(content, Operator, version.RowVersion, Publishable(), Processed("Treść."), [], T0).Failure!.Code.Should().Be("version_not_editable");
    }

    [Fact]
    public void A_copy_in_the_same_language_stays_a_translation_of_the_same_source_and_does_not_copy_the_major_change_flag()
    {
        var content = NewContent();
        var original = Draft(content).Revised(content, Publishable() with { IsMajorChange = true }, ProcessedBody);
        var translation = Succeeded(content.StartVersion(En, new VersionLine(null, false), original, ProcessedBody, Operator, T0));

        var copy = Succeeded(content.StartVersion(En, new VersionLine(VersionNo.First, false), translation, ProcessedBody, Operator, T0));

        translation.SourceVersionId.Should().Be(original.Id);
        copy.SourceVersionId.Should().Be(original.Id);
        copy.IsMajorChange.Should().BeFalse();
        copy.Body.Markdown.Should().Be(original.Body.Markdown);
        copy.References.Should().HaveCount(original.References.Count);
        copy.Media.Select(m => m.MediaId).Should().Equal(Media);
        copy.Completion.Should().Be(original.Completion);
    }

    [Fact]
    public void A_source_version_of_another_content_is_an_unknown_source()
    {
        var source = Draft(NewContent("a"));

        var copy = NewContent("b").StartVersion(Pl, new VersionLine(null, false), source, Processed(string.Empty), Operator, T0);

        copy.Failure!.Errors.Should().ContainSingle(e => e.Field == "fromVersionId" && e.Code == "unknown_version");
    }

    [Fact]
    public void The_line_allows_one_open_version_and_numbers_versions_after_the_highest()
    {
        var content = NewContent();

        content.StartVersion(Pl, new VersionLine(VersionNo.First, HasOpenVersion: true), null, Processed(string.Empty), Operator, T0)
            .Failure.Should().BeEquivalentTo(new { Code = "open_version_exists", Message = "Materiał ma już otwartą wersję w języku 'pl'." });
        Succeeded(content.StartVersion(Pl, new VersionLine(VersionNo.FromTrusted(3), false), null, Processed(string.Empty), Operator, T0))
            .VersionNo.Value.Should().Be(4);
    }
}
