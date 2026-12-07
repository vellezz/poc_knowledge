using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using static Materials.Domain.Tests.CatalogSamples;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Courses;

public class CourseVersionTests
{
    private static readonly ContentId A = ContentId.New();
    private static readonly ContentId B = ContentId.New();
    private static readonly ContentId C = ContentId.New();
    private static readonly ContentId D = ContentId.New();

    private static CourseRevisionInput PlanInput(params (string Title, ContentId[] Lessons)[] modules)
        => new("Kurs", null, null, null, null, null, false, ["mental"], ["sen"], [.. modules.Select(m => new ModuleInput(m.Title, [.. m.Lessons.Select(l => l.Value)]))]);

    private static CourseRevision Plan(params (string Title, ContentId[] Lessons)[] modules) => Revision(PlanInput(modules));

    private static Dictionary<ContentId, (int Module, LessonId Id, int Order)> Lessons(CourseVersion version)
        => version.Modules.SelectMany(m => m.Lessons.Select(l => (l.ContentId, Value: (m.Order, l.Id, l.Order)))).ToDictionary(x => x.ContentId, x => x.Value);

    [Fact]
    public void A_lesson_that_stays_in_its_module_keeps_its_id_and_a_moved_or_new_lesson_gets_a_new_one()
    {
        var course = NewCourse();
        var version = Draft(course).Revised(course, Plan(("M1", [A, B]), ("M2", [C])));
        var before = Lessons(version);
        var moduleIds = version.Modules.OrderBy(m => m.Order).Select(m => m.Id).ToList();

        version.Revised(course, Plan(("M1'", [B, A]), ("M2", [D, C])));
        var after = Lessons(version);

        after[A].Should().Be((0, before[A].Id, 1));
        after[B].Should().Be((0, before[B].Id, 0));
        after[C].Should().Be((1, before[C].Id, 1));
        after[D].Module.Should().Be(1);
        after[D].Id.Should().NotBe(before[A].Id).And.NotBe(before[B].Id).And.NotBe(before[C].Id);
        version.Modules.OrderBy(m => m.Order).Select(m => (m.Id, m.Title)).Should().Equal((moduleIds[0], "M1'"), (moduleIds[1], "M2"));

        version.Revised(course, Plan(("M1", [C])));
        var moved = Lessons(version);
        moved.Keys.Should().Equal(C);
        moved[C].Id.Should().NotBe(before[C].Id, "lekcja przeniesiona do innego modułu dostaje nowy identyfikator");
        version.Modules.Should().ContainSingle().Which.Id.Should().Be(moduleIds[0]);
    }

    [Fact]
    public void A_copy_keeps_positions_with_new_ids_and_does_not_copy_the_major_change_flag()
    {
        var course = NewCourse();
        var source = Draft(course).Revised(course, Revision(PlanInput(("M1", [A, B]), ("M2", [C])) with { IsMajorChange = true }));

        var copy = Draft(course, source, En);

        copy.SourceVersionId.Should().Be(source.Id);
        copy.IsMajorChange.Should().BeFalse();
        copy.Title.Should().Be("Kurs");
        copy.Experiences.Select(e => e.Code).Should().Equal(Exp("mental"));
        copy.Modules.OrderBy(m => m.Order).Select(m => (m.Order, m.Title, Lessons: string.Join(",", m.Lessons.OrderBy(l => l.Order).Select(l => l.ContentId))))
            .Should().Equal(source.Modules.OrderBy(m => m.Order).Select(m => (m.Order, m.Title, Lessons: string.Join(",", m.Lessons.OrderBy(l => l.Order).Select(l => l.ContentId)))));
        copy.Modules.SelectMany(m => m.Lessons).Select(l => l.Id).Should().NotIntersectWith(source.Modules.SelectMany(m => m.Lessons).Select(l => l.Id));
        copy.Modules.Select(m => m.Id).Should().NotIntersectWith(source.Modules.Select(m => m.Id));
    }

    [Fact]
    public void Publication_requires_experience_then_a_lesson_in_every_module_then_published_lessons()
    {
        var course = NewCourse();
        var version = Draft(course).MoveTo(course, VersionState.Approved);
        Result Publish(params ContentId[] published)
            => CourseLifecycle.Publish(course, version, null, Operator, null, Processed(version.Body.Markdown), [], published.ToHashSet(), T0);

        Publish().Failure!.Code.Should().Be("experience_required");

        var other = NewCourse("trzeci");
        var withoutLessons = Draft(other).Revised(other, Plan()).MoveTo(other, VersionState.Approved);
        CourseLifecycle.Publish(other, withoutLessons, null, Operator, null, Processed(withoutLessons.Body.Markdown), [], new HashSet<ContentId>(), T0).Failure!.Code.Should().Be("lessons_required");

        var lessons = NewCourse("czwarty");
        var withLessons = Draft(lessons).Revised(lessons, Plan(("M1", [A, B]), ("M2", [C]))).MoveTo(lessons, VersionState.Approved);
        withLessons.LessonContentIds.Should().BeEquivalentTo([A, B, C]);
        var missing = CourseLifecycle.Publish(lessons, withLessons, null, Operator, null, Processed(withLessons.Body.Markdown), [], new HashSet<ContentId> { B }, T0);
        missing.Failure!.Code.Should().Be("lesson_not_published");
        missing.Failure.Message.Should().Be("Lekcje nie mają opublikowanej wersji w języku 'pl' albo są usunięte.");
        missing.Failure.Details!["contentIds"].Should().BeEquivalentTo(new[] { A.Value, C.Value }.Order(), o => o.WithStrictOrdering());
        CourseLifecycle.Publish(lessons, withLessons, null, Operator, null, Processed(withLessons.Body.Markdown), [], new HashSet<ContentId> { A, B, C }, T0).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Revising_writes_the_body_and_refuses_an_invalid_one_a_citation_and_a_checklist()
    {
        var course = NewCourse();
        var version = Draft(course);
        version.Body.Markdown.Should().BeEmpty();
        Result Revise(MarkupResult body, params ValidationError[] unknownCodes)
            => CourseLifecycle.Revise(course, version, Operator, Plan(), body, unknownCodes, T0);

        Revise(Processed("Wstęp.")).IsSuccess.Should().BeTrue();
        version.Body.Markdown.Should().Be("Wstęp.");

        Revise(Invalid(":::nieznany\n:::")).Failure!.Errors.Select(e => (e.Code, e.Line)).Should().Equal(("unknown_block", 1));
        Revise(Processed("Tekst [1](cite:z1).", citations: [new MarkupCitation("z1", 1)])).Failure!.Errors
            .Select(e => (e.Code, e.Line)).Should().Equal(("unknown_source", 1));
        var withChecklist = Processed("x") with { ChecklistItems = [new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2")] };
        Revise(withChecklist).Failure!.Errors.Select(e => (e.Code, e.Field)).Should().Equal(("not_allowed", "bodyMarkdown"));
        Revise(Processed("y"), ValidationError.ForField("tags[0]", "unknown_tag", "Tag nie istnieje.")).Failure!.Errors
            .Select(e => e.Code).Should().Equal("unknown_tag");
        version.Body.Markdown.Should().Be("Wstęp.", "odrzucony zapis niczego nie zmienia");
    }

    [Fact]
    public void Revising_stores_the_references_and_media_of_the_body_and_the_next_save_replaces_them()
    {
        var course = NewCourse();
        var version = Draft(course);
        var body = Processed("Treść.",
            [MarkupReference.ToCode(ReferenceKind.Term, "melatonina", 1), MarkupReference.ToCode(ReferenceKind.Content, "drzemki", 1), MarkupReference.ToExternal(ReferenceKind.Quiz, Quiz, 3)],
            media: [Media]);

        ShouldSucceed(CourseLifecycle.Revise(course, version, Operator, Plan(), body, [], T0));

        version.References.Select(r => (r.Kind, r.ExternalId, r.Code)).Should().BeEquivalentTo(
        [
            (ReferenceKind.Term, (Guid?)null, "melatonina"),
            (ReferenceKind.Content, (Guid?)null, "drzemki"),
            (ReferenceKind.Quiz, (Guid?)Quiz, (string?)null),
        ]);
        version.Media.Select(m => m.MediaId).Should().Equal(Media);

        ShouldSucceed(CourseLifecycle.Revise(course, version, Operator, Plan(), Processed("Sama treść."), [], T0));

        (version.References.Count, version.Media.Count).Should().Be((0, 0));
    }

    [Fact]
    public void A_copy_carries_the_body_its_references_and_media_of_its_source()
    {
        var course = NewCourse();
        var source = Draft(course);
        var body = Processed("## Wstęp {#h1}", [MarkupReference.ToExternal(ReferenceKind.Quiz, Quiz, 1)], media: [Media]);
        ShouldSucceed(CourseLifecycle.Revise(course, source, Operator, Plan(("M1", [A])), body, [], T0));

        var copy = Draft(course, source, En);

        copy.Body.Should().Be(source.Body);
        copy.References.Select(r => (r.Kind, r.ExternalId, r.Code)).Should().Equal((ReferenceKind.Quiz, (Guid?)Quiz, (string?)null));
        copy.Media.Select(m => m.MediaId).Should().Equal(Media);
    }

    [Fact]
    public void Publication_is_blocked_by_an_invalid_body_then_by_broken_references_before_the_lessons_are_checked()
    {
        var course = NewCourse();
        var version = Draft(course).Revised(course, Plan(("M1", [A]))).MoveTo(course, VersionState.Approved);
        var broken = new[] { new ValidationError("unknown_term", "Pojęcie 'sen' nie istnieje.", 1) };
        Result Publish(MarkupResult body, IReadOnlyList<ValidationError> brokenReferences, params ContentId[] published)
            => CourseLifecycle.Publish(course, version, null, Operator, null, body, brokenReferences, published.ToHashSet(), T0);

        Publish(Invalid(":::nieznany\n:::"), broken).Failure!.Code.Should().Be("invalid_body");
        var refused = Publish(Processed("x"), broken);
        refused.Failure!.Code.Should().Be("broken_reference");
        refused.Failure.Errors.Should().Equal(broken);
        Publish(Processed("x"), []).Failure!.Code.Should().Be("lesson_not_published");
        Publish(Processed("x"), [], A).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Publishing_supersedes_the_current_publication_and_withdrawing_raises_course_events_with_the_snapshot()
    {
        var course = NewCourse();
        var previous = Draft(course).Revised(course, Plan(("M1", [A]))).MoveTo(course, VersionState.Published);
        var version = Draft(course).Revised(course, Revision(PlanInput(("M1", [A])) with { Tags = ["sen", "noc"] })).MoveTo(course, VersionState.Approved);

        CourseLifecycle.Publish(course, version, previous, Operator, null, Processed(version.Body.Markdown), [], new HashSet<ContentId> { A }, T0).IsSuccess.Should().BeTrue();

        previous.State.Should().Be(VersionState.Withdrawn);
        previous.DomainEvents.Should().BeEmpty();
        previous.WorkflowLog.Last().Should().BeEquivalentTo(new
        {
            FromState = (VersionState?)VersionState.Published, ToState = VersionState.Withdrawn, Operator.UserId, Comment = WorkflowComments.Superseded, At = T0,
        });
        version.WorkflowLog.Last().Should().BeEquivalentTo(new
        {
            FromState = (VersionState?)VersionState.Approved, ToState = VersionState.Published, Operator.UserId, Comment = (string?)null, At = T0,
        });
        version.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new CourseVersionPublished(course.Id, SlugOf("kurs"), version.Id, Lang("pl"), [Exp("mental")], [Dict("sen"), Dict("noc")], false, T0));
        course.LastPublishedAt.Should().Be(T0);

        version.ClearDomainEvents();
        version.Withdraw(course.Slug, Operator, null, T0).IsSuccess.Should().BeTrue();
        version.DomainEvents.OfType<CourseVersionWithdrawn>().Should().ContainSingle()
            .Which.Should().Be(new CourseVersionWithdrawn(course.Id, SlugOf("kurs"), version.Id, Lang("pl"), T0));
    }

    [Fact]
    public void Rejecting_needs_a_version_in_review_and_sending_back_an_approved_one()
    {
        var course = NewCourse();
        var inReview = Draft(course).MoveTo(course, VersionState.InReview);
        var otherCourse = NewCourse("inny");
        var approved = Draft(otherCourse).MoveTo(otherCourse, VersionState.Approved);

        inReview.SendBackToDraft(Operator, null, T0).Failure!.Code.Should().Be("invalid_transition");
        approved.Reject(Operator, "Popraw.", T0).Failure!.Code.Should().Be("invalid_transition");
        inReview.Reject(Operator, null, T0).Failure!.Code.Should().Be("validation_failed", "odrzucenie wymaga komentarza");
        inReview.Reject(Operator, "Popraw.", T0).IsSuccess.Should().BeTrue();
        inReview.ReviewComment.Should().Be("Popraw.");
        approved.SendBackToDraft(Operator, null, T0).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Deleting_a_course_is_never_blocked_by_lessons_and_every_published_version_announces_its_withdrawal()
    {
        var course = NewCourse();
        var pl = Draft(course).Revised(course, Plan(("M1", [A]))).MoveTo(course, VersionState.Published);
        var en = Draft(course, null, En).Revised(course, Plan(("M1", [A]))).MoveTo(course, VersionState.Published);

        CourseLifecycle.Delete(course, [pl, en], Operator, T0).IsSuccess.Should().BeTrue();

        course.IsDeleted.Should().BeTrue();
        course.DomainEvents.Should().BeEmpty("wycofanie ogłasza każda wersja sama");
        (pl.State, en.State).Should().Be((VersionState.Withdrawn, VersionState.Withdrawn));
        foreach (var version in new[] { pl, en })
        {
            version.WorkflowLog.Last().Should().BeEquivalentTo(new
            {
                FromState = (VersionState?)VersionState.Published, ToState = VersionState.Withdrawn, Operator.UserId, Comment = WorkflowComments.Deleted, At = T0,
            });
            version.DomainEvents.Should().ContainSingle().Which.Should().Be(
                new CourseVersionWithdrawn(course.Id, SlugOf("kurs"), version.Id, version.Language, T0));
        }
    }

    [Fact]
    public void A_draft_course_is_logged_as_created_and_the_line_allows_one_open_version()
    {
        var course = NewCourse();
        var version = Draft(course);

        version.State.Should().Be(VersionState.Draft);
        version.WorkflowLog.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { FromState = (VersionState?)null, ToState = VersionState.Draft, Operator.UserId, At = T0 });
        course.StartVersion(Pl, new VersionLine(VersionNo.First, true), null, Operator, T0).Failure!.Message
            .Should().Be("Kurs ma już otwartą wersję w języku 'pl'.");
    }
}
