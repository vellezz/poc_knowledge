using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using PersonRole = Materials.Catalog.Domain.Common.PersonRole;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferencePlacement = Materials.Catalog.Domain.Common.ReferencePlacement;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Contents;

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

    [Fact]
    public void A_new_empty_draft_is_logged_as_created_and_has_the_processed_empty_body()
    {
        var content = NewContent();

        var version = Draft(content);

        version.State.Should().Be(VersionState.Draft);
        (version.Language, version.VersionNo, version.SourceVersionId).Should().Be((Pl, VersionNo.First, (ContentVersionId?)null));
        version.Body.Markdown.Should().BeEmpty();
        version.Body.FormatVersion.Should().Be(MarkupProcessor.FormatVersion);
        version.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, null, VersionState.Draft, "autor-1", null, T0));
    }

    [Fact]
    public void Revise_replaces_the_fields_and_collections_and_recomputes_references_and_media()
    {
        var version = Draft(NewContent());
        var revision = Publishable() with
        {
            Persons = [new PersonCredit("kowalski", PersonRole.Author), new PersonCredit("nowak", PersonRole.Reviewer)],
            Sources = [new SourceEntry("z1", "Książka", null, null)],
            FollowUps = [new FollowUpEntry(ReferenceKind.Quiz, OtherQuiz, "Sprawdź się", ReferenceRole.Checks, true)],
            RequiredQuizIds = new HashSet<Guid> { Quiz, OtherQuiz },
        };

        version.Revise(revision, Processed(Body));

        version.Title.Should().Be("Tytuł");
        version.Experiences.Select(e => e.Code).Should().Equal("mental");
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

        version.Revise(ContentRevision.Empty with { Title = "Drugi" }, Processed("Sama treść."));

        version.Title.Should().Be("Drugi");
        (version.Experiences.Count, version.People.Count, version.Sources.Count, version.FollowUps.Count, version.References.Count, version.Media.Count)
            .Should().Be((0, 0, 0, 0, 0, 0));
        version.HasCompletionCondition.Should().BeFalse();
    }

    [Fact]
    public void Revise_accepts_only_a_valid_body_and_only_a_draft()
    {
        var content = NewContent();
        var version = Draft(content);

        var revise = () => version.Revise(Publishable(), MarkupProcessor.Process(":::nieznany\n:::"));
        revise.Should().Throw<ArgumentException>();

        version.Revise(Publishable(), Processed("Treść."));
        version.MoveTo(content, VersionState.InReview);
        version.EnsureEditable().Failure!.Code.Should().Be("version_not_editable");
        var reviseSubmitted = () => version.Revise(Publishable(), Processed("Treść."));
        reviseSubmitted.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_copy_in_the_same_language_stays_a_translation_of_the_same_source_and_does_not_copy_the_major_change_flag()
    {
        var content = NewContent();
        var original = Draft(content);
        original.Revise(Publishable() with { IsMajorChange = true }, Processed(Body));
        var translation = Draft(content, En, original);

        var copy = ContentVersion.StartDraft(content.Id, En, VersionNo.After(VersionNo.First), translation, "autor-2", T0);

        translation.SourceVersionId.Should().Be(original.Id);
        copy.SourceVersionId.Should().Be(original.Id);
        copy.IsMajorChange.Should().BeFalse();
        copy.Body.Markdown.Should().Be(original.Body.Markdown);
        copy.References.Should().HaveCount(original.References.Count);
        copy.Media.Select(m => m.MediaId).Should().Equal(Media);
        copy.Completion.Should().Be(original.Completion);
    }

    [Fact]
    public void A_copy_from_another_content_is_a_programmer_error()
    {
        var source = Draft(NewContent("a"));

        var copy = () => Draft(NewContent("b"), Pl, source);

        copy.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Submitting_clears_and_rejecting_sets_the_review_comment()
    {
        var content = NewContent();
        var version = Draft(content);
        var reviewer = new EditorialActor("recenzent-1", [EditorialPermission.Review]);

        version.MoveTo(content, VersionState.InReview);
        version.ApplyTransition(Step(version.PlanTransition(VersionState.Draft, reviewer, " popraw ")), content, [], T0);
        version.ReviewComment.Should().Be("popraw");
        version.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.InReview, VersionState.Draft, "recenzent-1", "popraw", T0));

        version.ApplyTransition(Step(version.PlanTransition(VersionState.InReview, Operator, null)), content, [], T0);
        version.ReviewComment.Should().BeNull();
    }

    [Fact]
    public void Publishing_stamps_the_time_logs_superseded_versions_first_and_raises_the_publication_with_the_snapshot()
    {
        var content = NewContent();
        var version = Draft(content);
        version.Revise(Publishable() with { Tags = ["sen", "noc"], IsMajorChange = true }, Processed("Treść."));
        version.MoveTo(content, VersionState.Approved);
        var previous = ContentVersionId.New();
        var at = T0.AddHours(1);

        version.ApplyTransition(Step(version.PlanTransition(VersionState.Published, Operator, null)), content, [previous], at);

        (version.State, version.PublishedAt).Should().Be((VersionState.Published, (DateTimeOffset?)at));
        version.DomainEvents.Should().HaveCount(3);
        version.DomainEvents[0].Should().BeEquivalentTo(
            new VersionStateChanged(SubjectKind.Content, previous.Value, VersionState.Published, VersionState.Withdrawn, "operator-1", WorkflowComments.Superseded, at));
        version.DomainEvents[1].Should().BeEquivalentTo(
            new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Approved, VersionState.Published, "operator-1", null, at));
        version.DomainEvents[2].Should().BeOfType<ContentVersionPublished>().Which.Should().BeEquivalentTo(new
        {
            ContentId = content.Id, Slug = "sen", VersionId = version.Id, Language = "pl",
            Experiences = new[] { "mental" }, Tags = new[] { "sen", "noc" }, IsMajorChange = true, OccurredAt = at,
        });
    }

    [Fact]
    public void Withdrawing_raises_the_withdrawal_and_keeps_the_publication_time()
    {
        var content = NewContent();
        var version = Draft(content);
        version.Revise(Publishable(), Processed("Treść."));
        version.MoveTo(content, VersionState.Published);

        version.ApplyTransition(Step(version.PlanTransition(VersionState.Withdrawn, Operator, null)), content, [], T0.AddDays(1));

        (version.State, version.PublishedAt).Should().Be((VersionState.Withdrawn, (DateTimeOffset?)T0));
        version.DomainEvents.OfType<ContentVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new ContentVersionWithdrawn(content.Id, "sen", version.Id, "pl", T0.AddDays(1)));
    }

    [Fact]
    public void Applying_a_step_planned_for_another_state_or_supersession_without_publication_is_a_programmer_error()
    {
        var content = NewContent();
        var version = Draft(content);
        var submit = Step(version.PlanTransition(VersionState.InReview, Operator, null));
        version.ApplyTransition(submit, content, [], T0);

        var again = () => version.ApplyTransition(submit, content, [], T0);
        again.Should().Throw<InvalidOperationException>();

        var approve = Step(version.PlanTransition(VersionState.Approved, Operator, null));
        var supersedingApproval = () => version.ApplyTransition(approve, content, [ContentVersionId.New()], T0);
        supersedingApproval.Should().Throw<InvalidOperationException>();

        var otherParent = () => version.ApplyTransition(approve, NewContent("inny"), [], T0);
        otherParent.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void The_line_allows_one_open_version()
        => ContentVersion.OpenVersionExists(Pl).Should().BeEquivalentTo(new
        {
            Code = "open_version_exists",
            Message = "Materiał ma już otwartą wersję w języku 'pl'.",
        });
}
