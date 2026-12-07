using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using static Materials.Domain.Tests.CatalogSamples;
using PersonRole = Materials.Domain.Common.PersonRole;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;
using ReferencePlacement = Materials.Domain.Common.ReferencePlacement;
using ReferenceRole = Materials.Domain.Common.ReferenceRole;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Contents;

public class ContentVersionTests
{
    private static readonly string QuizCode = ExternalId.Format(Quiz);
    private static readonly string MediaCode = ExternalId.Format(Media);

    private static string Body => $$"""
        Zobacz [pojęcie](term:melatonina) i [materiał](content:{{LinkedContent}}), źródło [1](cite:z1).

        ![Sypialnia](media:{{MediaCode}})

        :::embed{kind=quiz code={{QuizCode}}}
        :::
        """;

    private static MarkupResult ProcessedBody => Processed(Body,
        [MarkupReference.ToCode(ReferenceKind.Term, "melatonina", 1), MarkupReference.ToExternal(ReferenceKind.Content, LinkedContent, 1), MarkupReference.ToExternal(ReferenceKind.Quiz, Quiz, 5)],
        [new MarkupCitation("z1", 1)],
        [Media]);

    [Fact]
    public void A_new_empty_draft_is_logged_as_created_and_has_the_processed_empty_body()
    {
        var content = NewContent();

        var version = Draft(content);

        version.State.Should().Be(VersionState.Draft);
        (version.Language, version.VersionNo, version.SourceVersionId).Should().Be((Pl, VersionNo.First, (ContentVersionId?)null));
        version.Body.Markdown.Should().BeEmpty();
        version.Body.FormatVersion.Should().Be(MarkupFormat.FormatVersion);
        version.DomainEvents.Should().BeEmpty();
        version.WorkflowLog.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { FromState = (VersionState?)null, ToState = VersionState.Draft, Operator.UserId, Comment = (string?)null, At = T0 });
    }

    [Fact]
    public void Revise_replaces_the_fields_and_collections_and_recomputes_references_and_media()
    {
        var content = NewContent();
        var version = Draft(content);
        var revision = Revision(PublishableInput() with
        {
            Persons = [new PersonCreditInput("kowalski", "author"), new PersonCreditInput("nowak", "reviewer")],
            Sources = [new SourceInput("z1", "Książka", null, null)],
            FollowUps = [new FollowUpInput("quiz", ExternalId.Format(OtherQuiz), "Sprawdź się", "checks", true)],
            RequiredQuizCodes = [QuizCode, ExternalId.Format(OtherQuiz)],
        });

        version.Revised(content, revision, ProcessedBody);

        version.Title.Should().Be("Tytuł");
        version.Experiences.Select(e => e.Code).Should().Equal(Exp("mental"));
        version.People.Select(p => (p.Code, p.Role, p.Order)).Should().Equal((Dict("kowalski"), PersonRole.Author, 0), (Dict("nowak"), PersonRole.Reviewer, 1));
        version.Sources.Should().ContainSingle(s => s.Code == "z1" && s.Order == 0);
        version.FollowUps.Should().ContainSingle(f => f.ExternalId == OtherQuiz && f.Order == 0);
        version.References.Select(r => (r.Kind, r.ExternalId, r.Code, r.Placement, r.Role, r.RequiredForCompletion)).Should().BeEquivalentTo(
        [
            (ReferenceKind.Term, (Guid?)null, "melatonina", ReferencePlacement.Body, (ReferenceRole?)null, false),
            (ReferenceKind.Content, (Guid?)LinkedContent, (string?)null, ReferencePlacement.Body, (ReferenceRole?)null, false),
            (ReferenceKind.Quiz, (Guid?)Quiz, (string?)null, ReferencePlacement.Body, (ReferenceRole?)ReferenceRole.Checks, true),
            (ReferenceKind.Quiz, (Guid?)OtherQuiz, (string?)null, ReferencePlacement.FollowUp, (ReferenceRole?)ReferenceRole.Checks, true),
        ]);
        version.Media.Select(m => m.MediaId).Should().Equal(Media);
        version.HasCompletionCondition.Should().BeTrue();
        version.WorkflowLog.Should().ContainSingle("zapis szkicu nie zmienia stanu");

        version.Revised(content, Revision(Input("Drugi")), Processed("Sama treść."));

        version.Title.Should().Be("Drugi");
        (version.Experiences.Count, version.People.Count, version.Sources.Count, version.FollowUps.Count, version.References.Count, version.Media.Count)
            .Should().Be((0, 0, 0, 0, 0, 0));
        version.HasCompletionCondition.Should().BeFalse();
    }

    [Fact]
    public void The_checklist_items_of_the_body_are_kept_with_the_version_and_follow_every_save()
    {
        var content = NewContent();
        var version = Draft(content);
        var withChecklist = Processed("Lista.") with { ChecklistItems = [new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2")] };

        version.Revised(content, Revision(Input()), withChecklist);

        version.ChecklistItems.Select(i => (i.BlockId, i.ItemId)).Should().Equal(("l1", "i1"), ("l1", "i2"));

        version.Revised(content, Revision(Input()), Processed("Bez listy."));

        version.ChecklistItems.Should().BeEmpty();
    }

    [Fact]
    public void An_invalid_body_or_unknown_codes_are_one_validation_failure_and_change_nothing()
    {
        var content = NewContent();
        var version = Draft(content);
        var unknown = ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'x' nie istnieje w języku 'pl'.");

        var result = ContentLifecycle.Revise(content, version, Operator, Publishable(), Invalid(":::nieznany\n:::"), [unknown], T0.AddHours(1));

        result.Failure!.Code.Should().Be("validation_failed");
        result.Failure.Errors.Should().Contain(unknown).And.Contain(e => e.Line != null);
        (version.Title, content.UpdatedAt).Should().Be((string.Empty, T0));
    }

    [Fact]
    public void Only_a_draft_can_be_saved_by_a_writer_and_a_save_marks_the_content_as_changed()
    {
        var content = NewContent();
        var version = Draft(content);
        var reader = new EditorialActor("czytelnik", [EditorialPermission.Review]);

        ContentLifecycle.Revise(content, version, reader, Publishable(), Processed("Treść."), [], T0).Failure!.Code.Should().Be("forbidden");
        ContentLifecycle.Revise(content, version, Operator, Publishable(), Processed("Treść."), [], T0.AddHours(1)).IsSuccess.Should().BeTrue();
        content.UpdatedAt.Should().Be(T0.AddHours(1));

        version.MoveTo(content, VersionState.InReview);
        ContentLifecycle.Revise(content, version, Operator, Publishable(), Processed("Treść."), [], T0).Failure!.Code.Should().Be("version_not_editable");
    }

    [Fact]
    public void A_citation_without_a_source_and_a_required_quiz_that_is_not_referenced_are_refused_with_their_place()
    {
        var content = NewContent();
        var version = Draft(content);
        var unknownTag = ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'sen' nie istnieje w języku 'pl'.");
        var revision = Revision(PublishableInput() with { RequiredQuizCodes = [QuizCode, ExternalId.Format(OtherQuiz)] });

        var result = ContentLifecycle.Revise(content, version, Operator, revision, ProcessedBody, [unknownTag], T0);

        result.Failure!.Errors.Select(e => (e.Code, e.Line, e.Field)).Should().Equal(
            ("unknown_source", 1, null), ("unknown_tag", null, "tags[0]"), ("unknown_required_quiz", null, "requiredQuizCodes[1]"));
        version.Title.Should().BeEmpty();
    }

    [Fact]
    public void A_copy_in_the_same_language_stays_a_translation_of_the_same_source_and_does_not_copy_the_major_change_flag()
    {
        var content = NewContent();
        var original = Draft(content).Revised(content, Revision(PublishableInput() with { IsMajorChange = true, Sources = [new SourceInput("z1", "Książka", null, null)] }), ProcessedBody);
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
        var source = Draft(NewContent());

        var copy = NewContent().StartVersion(Pl, new VersionLine(null, false), source, Processed(string.Empty), Operator, T0);

        copy.Failure!.Errors.Should().ContainSingle(e => e.Field == "fromVersionId" && e.Code == "unknown_version");
    }

    [Fact]
    public void The_line_allows_one_open_version_and_numbers_versions_after_the_highest()
    {
        var content = NewContent();

        content.StartVersion(Pl, new VersionLine(VersionNo.First, HasOpenVersion: true), null, Processed(string.Empty), Operator, T0)
            .Failure.Should().BeEquivalentTo(new { Code = "open_version_exists", Message = "Materiał ma już otwartą wersję w języku 'pl'." });
        Succeeded(content.StartVersion(Pl, new VersionLine(VersionNo.FromStored(3), false), null, Processed(string.Empty), Operator, T0))
            .VersionNo.Value.Should().Be(4);
    }
}
