using Materials.Application.BuildingBlocks;
using Materials.Application.Features.Library.Checklists.MarkChecklistItem;
using Materials.Application.Features.Library.Enrollments.EnrollInCourse;
using Materials.Application.Features.Library.Enrollments.OpenLesson;
using Materials.Application.Features.Library.Favorites.AddCourseFavorite;
using Materials.Application.Features.Library.Favorites.AddFavorite;
using Materials.Application.Features.Library.Favorites.RemoveFavorite;
using Materials.Application.Features.Library.Progress.OpenContent;
using Materials.Application.Features.Library.Progress.RecordProgress;
using Materials.Application.Features.Library.Ratings.RateContent;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Favorites.Events;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Ratings;

namespace Materials.Application.Tests.Features.Library;

public class ClientEventCommandTests
{
    private static readonly UserId User = UserId.Create("user-1").Ok();
    private static readonly DateTimeOffset At = FakeClock.T0.AddMinutes(-5);
    private static readonly Guid ContentId = Guid.NewGuid();

    private readonly PipelineHarness _app = new();

    public ClientEventCommandTests() => _app.User.Subject = User.Value;

    [Fact]
    public async Task Opening_starts_the_progress_raises_ContentOpened_and_marks_the_event()
    {
        var version = _app.Catalog.Version(ContentId);
        var id = Guid.NewGuid();

        (await _app.SendAsync(new OpenContentCommand(id, At, Exp("mental"), ContentId, version.VersionId))).IsSuccess.Should().BeTrue();

        var progress = _app.Progresses.Items.Should().ContainSingle().Subject;
        progress.DomainEvents.Should().Contain(new ContentOpened(User, ContentId, version.VersionId, Lang("pl"), At));
        _app.Processed.Items.Should().ContainSingle().Which.ClientEventId.Should().Be(id);
        (await _app.SendAsync(new OpenContentCommand(id, At, Exp("mental"), ContentId, version.VersionId))).Failure.Should().Be(ProcessedClientEventErrors.AlreadyApplied);
    }

    [Fact]
    public async Task Opening_checks_the_version_against_the_catalog_and_writes_nothing_when_refused()
    {
        var version = _app.Catalog.Version(ContentId);

        (await _app.SendAsync(new OpenContentCommand(Guid.NewGuid(), At, Exp("mental"), ContentId, Guid.NewGuid()))).Failure!.Code.Should().Be("unknown_content");
        (await _app.SendAsync(new OpenContentCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), version.VersionId))).Failure!.Code.Should().Be("invalid_value");
        (await _app.SendAsync(new OpenContentCommand(Guid.NewGuid(), At, Exp("fizjo"), ContentId, version.VersionId))).Failure!.Code.Should().Be("not_in_experience");

        _app.Progresses.Items.Should().BeEmpty();
        _app.Processed.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Progress_is_reported_into_the_existing_progress()
    {
        var version = _app.Catalog.Version(ContentId);
        await _app.SendAsync(new RecordProgressCommand(Guid.NewGuid(), At, Exp("mental"), ContentId, version.VersionId, 30, 100, 20));

        (await _app.SendAsync(new RecordProgressCommand(Guid.NewGuid(), At.AddMinutes(1), Exp("mental"), ContentId, version.VersionId, 10, null, 5))).IsSuccess.Should().BeTrue();

        var progress = _app.Progresses.Items.Should().ContainSingle().Subject;
        (progress.ProgressPercent, progress.MaxPosition, progress.TimeSpentSec).Should().Be((30, 100, 25L));
        progress.DomainEvents.OfType<ContentOpened>().Should().BeEmpty("zgłoszony postęp nie jest otwarciem");
        _app.Processed.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_checklist_item_must_belong_to_the_version_checklists()
    {
        var version = _app.Catalog.Version(ContentId);
        _app.Catalog.Checklists[version.VersionId] = [new ChecklistItemRef("l1", "i1")];

        (await _app.SendAsync(new MarkChecklistItemCommand(Guid.NewGuid(), At, Exp("mental"), ContentId, version.VersionId, "l1", "i2", true)))
            .Failure.Should().Be(ChecklistStateErrors.UnknownItem);
        (await _app.SendAsync(new MarkChecklistItemCommand(Guid.NewGuid(), At, Exp("mental"), ContentId, version.VersionId, "l1", "i1", true))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new MarkChecklistItemCommand(Guid.NewGuid(), At.AddMinutes(-1), Exp("mental"), ContentId, version.VersionId, "l1", "i1", false))).IsSuccess.Should().BeTrue();

        _app.Checklists.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new { BlockId = "l1", ItemId = "i1", Done = true, At });
        _app.Processed.Items.Should().HaveCount(2, "starsze zdarzenie jest zastosowane, choć niczego nie zmienia");
    }

    [Fact]
    public async Task A_rating_is_submitted_then_replaced_by_a_later_one()
    {
        _app.Catalog.Version(ContentId);

        await _app.SendAsync(new RateContentCommand(Guid.NewGuid(), At, Exp("mental"), ContentId, 4));
        (await _app.SendAsync(new RateContentCommand(Guid.NewGuid(), At.AddMinutes(1), Exp("mental"), ContentId, 2))).IsSuccess.Should().BeTrue();

        _app.Ratings.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Rating = 2, At = At.AddMinutes(1) });
        (await _app.SendAsync(new RateContentCommand(Guid.NewGuid(), At, Exp("fizjo"), ContentId, 5))).Failure!.Code.Should().Be("not_in_experience");
        (await _app.SendAsync(new RateContentCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), 5))).Failure!.Code.Should().Be("unknown_content");
    }

    [Fact]
    public async Task A_course_is_a_favorite_of_its_own_kind_checked_against_the_catalog()
    {
        var course = _app.Catalog.Course(ContentId);

        (await _app.SendAsync(new AddCourseFavoriteCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid()))).Failure.Should().Be(LibraryErrors.UnknownCourse);
        (await _app.SendAsync(new AddCourseFavoriteCommand(Guid.NewGuid(), At, Exp("fizjo"), course.CourseId))).Failure.Should().Be(LibraryErrors.NotInExperience);
        (await _app.SendAsync(new AddCourseFavoriteCommand(Guid.NewGuid(), At, Exp("mental"), course.CourseId))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new AddCourseFavoriteCommand(Guid.NewGuid(), At.AddMinutes(1), Exp("mental"), course.CourseId))).IsSuccess.Should().BeTrue();
        var favorite = _app.Favorites.Items.Should().ContainSingle().Subject;
        favorite.DomainEvents.Should().Equal(new FavoriteAdded(User, FavoriteKind.Course, course.CourseId, At));

        (await _app.SendAsync(new RemoveFavoriteCommand(Guid.NewGuid(), FavoriteKind.Content, course.CourseId))).IsSuccess.Should().BeTrue();
        _app.Favorites.Items.Should().ContainSingle("usunięcie ulubionego materiału nie dotyka kursu o tym samym identyfikatorze");
        (await _app.SendAsync(new RemoveFavoriteCommand(Guid.NewGuid(), FavoriteKind.Course, course.CourseId))).IsSuccess.Should().BeTrue();
        _app.Favorites.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task A_favorite_is_added_once_and_removed_even_when_already_gone()
    {
        _app.Catalog.Version(ContentId);

        await _app.SendAsync(new AddFavoriteCommand(Guid.NewGuid(), At, Exp("mental"), ContentId));
        (await _app.SendAsync(new AddFavoriteCommand(Guid.NewGuid(), At.AddMinutes(1), Exp("mental"), ContentId))).IsSuccess.Should().BeTrue();
        var favorite = _app.Favorites.Items.Should().ContainSingle().Subject;
        favorite.DomainEvents.Should().Equal(new FavoriteAdded(User, FavoriteKind.Content, ContentId, At));

        (await _app.SendAsync(new RemoveFavoriteCommand(Guid.NewGuid(), FavoriteKind.Content, ContentId))).IsSuccess.Should().BeTrue();
        (await _app.SendAsync(new RemoveFavoriteCommand(Guid.NewGuid(), FavoriteKind.Content, ContentId))).IsSuccess.Should().BeTrue();

        _app.Favorites.Items.Should().BeEmpty();
        _app.Processed.Items.Should().HaveCount(4);
    }

    [Fact]
    public async Task Enrolling_creates_the_enrollment_and_re_enrolling_moves_it()
    {
        var course = _app.Catalog.Course(ContentId);
        var newer = course with { CourseVersionId = Guid.NewGuid() };
        _app.Catalog.Courses[newer.CourseVersionId] = newer;

        await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("mental"), course.CourseId, course.CourseVersionId));
        (await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At.AddDays(1), Exp("mental"), course.CourseId, newer.CourseVersionId))).IsSuccess.Should().BeTrue();

        var enrollment = _app.Enrollments.Items.Should().ContainSingle().Subject;
        (enrollment.CourseVersionId, enrollment.EnrolledAt, enrollment.MovedAt).Should().Be((newer.CourseVersionId, At, (DateTimeOffset?)At.AddDays(1)));
        enrollment.DomainEvents.Should().Equal(new CourseEnrolled(User, course.CourseId, course.CourseVersionId, Lang("pl"), At));
        _app.UserLock.Items.Should().Equal([User, User], "każdy zapis bierze blokadę użytkownika");
    }

    [Fact]
    public async Task Progress_completing_the_last_lesson_completes_the_course_in_the_same_command()
    {
        var other = Guid.NewGuid();
        var course = _app.Catalog.Course(ContentId, other);
        var version = _app.Catalog.Version(ContentId, percent: 80, minSec: null);
        var otherVersion = _app.Catalog.Version(other, percent: 80, minSec: null);
        await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("mental"), course.CourseId, course.CourseVersionId));
        await _app.SendAsync(new RecordProgressCommand(Guid.NewGuid(), At.AddMinutes(1), Exp("mental"), other, otherVersion.VersionId, 100, null, null));

        (await _app.SendAsync(new RecordProgressCommand(Guid.NewGuid(), At.AddMinutes(2), Exp("mental"), ContentId, version.VersionId, 90, null, null))).IsSuccess.Should().BeTrue();

        _app.Progresses.Items.Single(p => p.ContentId == ContentId).CompletedAt.Should().Be(At.AddMinutes(2));
        var enrollment = _app.Enrollments.Items.Single();
        enrollment.CompletedAt.Should().Be(At.AddMinutes(2));
        enrollment.DomainEvents.OfType<CourseCompleted>().Should().ContainSingle();
        _app.UserLock.Items.Should().Equal(User, User, User);
    }

    [Fact]
    public async Task Enrolling_needs_a_version_of_the_named_course_in_the_reader_experience()
    {
        var course = _app.Catalog.Course(ContentId);

        (await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("mental"), course.CourseId, Guid.NewGuid()))).Failure.Should().Be(EnrollmentErrors.UnknownCourse);
        (await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), course.CourseVersionId))).Failure.Should().Be(EnrollmentErrors.UnknownCourse);
        (await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("fizjo"), course.CourseId, course.CourseVersionId))).Failure!.Code.Should().Be("not_in_experience");
        _app.Enrollments.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Opening_a_lesson_needs_an_enrollment_and_a_lesson_of_its_version()
    {
        var course = _app.Catalog.Course(ContentId);
        var lesson = course.Lessons[0].LessonId;

        (await _app.SendAsync(new OpenLessonCommand(Guid.NewGuid(), Exp("mental"), course.CourseId, lesson))).Failure.Should().Be(EnrollmentErrors.NotEnrolled);
        await _app.SendAsync(new EnrollInCourseCommand(Guid.NewGuid(), At, Exp("mental"), course.CourseId, course.CourseVersionId));
        (await _app.SendAsync(new OpenLessonCommand(Guid.NewGuid(), Exp("mental"), course.CourseId, Guid.NewGuid()))).Failure.Should().Be(EnrollmentErrors.UnknownLesson);
        (await _app.SendAsync(new OpenLessonCommand(Guid.NewGuid(), Exp("mental"), course.CourseId, lesson))).IsSuccess.Should().BeTrue();

        _app.Enrollments.Items.Single().LastLessonId.Should().Be(lesson);
        _app.Processed.Items.Should().HaveCount(2, "zapis i otwarcie lekcji; odmowy nie mają znacznika");
    }

    [Fact]
    public async Task A_lost_race_on_the_first_write_is_rerun_and_sees_the_winner()
    {
        _app.Catalog.Version(ContentId);
        _app.UnitOfWork.SaveFailures.Enqueue(new ConcurrencyConflictException(new InvalidOperationException()));

        (await _app.SendAsync(new AddFavoriteCommand(Guid.NewGuid(), At, Exp("mental"), ContentId))).IsSuccess.Should().BeTrue();

        _app.UnitOfWork.Log.Should().Equal("begin", "save", "rollback", "discard", "begin", "save", "commit");
        _app.Favorites.Items.Should().ContainSingle();
        _app.Processed.Items.Should().ContainSingle();
    }
}
