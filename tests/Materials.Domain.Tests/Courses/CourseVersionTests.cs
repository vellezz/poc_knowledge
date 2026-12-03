using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;
using static Materials.Domain.Tests.CatalogSamples;
using SubjectKind = Materials.Domain.Common.SubjectKind;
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
            => CourseLifecycle.Publish(course, version, null, Operator, null, published.ToHashSet(), T0);

        Publish().Failure!.Code.Should().Be("experience_required");

        var other = NewCourse("trzeci");
        var withoutLessons = Draft(other).Revised(other, Plan()).MoveTo(other, VersionState.Approved);
        CourseLifecycle.Publish(other, withoutLessons, null, Operator, null, new HashSet<ContentId>(), T0).Failure!.Code.Should().Be("lessons_required");

        var lessons = NewCourse("czwarty");
        var withLessons = Draft(lessons).Revised(lessons, Plan(("M1", [A, B]), ("M2", [C]))).MoveTo(lessons, VersionState.Approved);
        withLessons.LessonContentIds.Should().BeEquivalentTo([A, B, C]);
        var missing = CourseLifecycle.Publish(lessons, withLessons, null, Operator, null, new HashSet<ContentId> { B }, T0);
        missing.Failure!.Code.Should().Be("lesson_not_published");
        missing.Failure.Message.Should().Be("Lekcje nie mają opublikowanej wersji w języku 'pl' albo są usunięte.");
        missing.Failure.Details!["contentIds"].Should().BeEquivalentTo(new[] { A.Value, C.Value }.Order(), o => o.WithStrictOrdering());
        CourseLifecycle.Publish(lessons, withLessons, null, Operator, null, new HashSet<ContentId> { A, B, C }, T0).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Publishing_supersedes_the_current_publication_and_withdrawing_raises_course_events_with_the_snapshot()
    {
        var course = NewCourse();
        var previous = Draft(course).Revised(course, Plan(("M1", [A]))).MoveTo(course, VersionState.Published);
        var version = Draft(course).Revised(course, Revision(PlanInput(("M1", [A])) with { Tags = ["sen", "noc"] })).MoveTo(course, VersionState.Approved);

        CourseLifecycle.Publish(course, version, previous, Operator, null, new HashSet<ContentId> { A }, T0).IsSuccess.Should().BeTrue();

        previous.State.Should().Be(VersionState.Withdrawn);
        previous.DomainEvents.Should().BeEquivalentTo(new object[]
        {
            new VersionStateChanged(SubjectKind.Course, previous.Id.Value, VersionState.Published, VersionState.Withdrawn, Operator.UserId, WorkflowComments.Superseded, T0),
        }, o => o.PreferringRuntimeMemberTypes());
        version.DomainEvents.Should().BeEquivalentTo(new object[]
        {
            new VersionStateChanged(SubjectKind.Course, version.Id.Value, VersionState.Approved, VersionState.Published, Operator.UserId, null, T0),
            new CourseVersionPublished(course.Id, SlugOf("kurs"), version.Id, Lang("pl"), [Exp("mental")], [Dict("sen"), Dict("noc")], false, T0),
        }, o => o.WithStrictOrdering().PreferringRuntimeMemberTypes());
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
            version.DomainEvents.Should().BeEquivalentTo(new object[]
            {
                new VersionStateChanged(SubjectKind.Course, version.Id.Value, VersionState.Published, VersionState.Withdrawn, Operator.UserId, WorkflowComments.Deleted, T0),
                new CourseVersionWithdrawn(course.Id, SlugOf("kurs"), version.Id, version.Language, T0),
            }, o => o.WithStrictOrdering().PreferringRuntimeMemberTypes());
        }
    }

    [Fact]
    public void A_draft_course_is_logged_as_created_and_the_line_allows_one_open_version()
    {
        var course = NewCourse();
        var version = Draft(course);

        version.State.Should().Be(VersionState.Draft);
        version.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<VersionStateChanged>().Which.Subject.Should().Be(SubjectKind.Course);
        course.StartVersion(Pl, new VersionLine(VersionNo.First, true), null, Operator, T0).Failure!.Message
            .Should().Be("Kurs ma już otwartą wersję w języku 'pl'.");
    }
}
