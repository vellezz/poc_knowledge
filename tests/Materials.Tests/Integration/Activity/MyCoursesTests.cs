using System.Net;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Activity.ActivityApi;
using static Materials.Tests.Integration.Activity.LibraryApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// <c>GET /v1/me/courses</c> i <c>/v1/me/courses/{courseId}</c>: zapisy na kursy widoczne dla (experience, język);
/// lekcje wersji zapisu z widocznym materiałem, każda z informacją o ukończeniu.
/// </summary>
[Collection("app")]
public class MyCoursesTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _events = fixture.User("user-1");
    private readonly HttpClient _me = fixture.Me("user-1");
    private SeededContent _first = null!;
    private SeededContent _second = null!;
    private SeededContent _third = null!;
    private SeededCourse _course = null!;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _first = await SeedContentAsync(fixture, "lekcja-1");
        _second = await SeedContentAsync(fixture, "lekcja-2");
        _third = await SeedContentAsync(fixture, "lekcja-3");
        _course = await SeedCourseAsync(fixture, "kurs", [_first.ContentId, _second.ContentId, _third.ContentId]);
    }

    public ValueTask DisposeAsync()
    {
        _events.Dispose();
        _me.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task An_enrollment_shows_its_version_lessons_with_completion_and_the_last_lesson()
    {
        await _events.PostAsync(Enroll(_course, T0), LessonOpened(_course, _course.LessonIds[1], T0.AddMinutes(1)), Finish(_second, T0.AddMinutes(2)));

        var course = await _me.GetOkAsync($"{Routes.Me.Courses}/{_course.CourseId}");

        course.GetProperty("courseId").GetGuid().Should().Be(_course.CourseId);
        course.GetProperty("courseVersionId").GetGuid().Should().Be(_course.CourseVersionId);
        course.GetProperty("lastLessonId").GetGuid().Should().Be(_course.LessonIds[1]);
        course.GetProperty("enrolledAt").GetDateTimeOffset().Should().Be(T0);
        course.NullOrAbsent("completedAt").Should().BeTrue();
        course.GetProperty("completedLessons").GetInt32().Should().Be(1);
        course.GetProperty("totalLessons").GetInt32().Should().Be(3);
        course.GetProperty("lessons").EnumerateArray()
            .Select(l => (l.GetProperty("lessonId").GetGuid(), l.GetProperty("contentId").GetGuid(), l.GetProperty("completed").GetBoolean()))
            .Should().Equal(
                (_course.LessonIds[0], _first.ContentId, false),
                (_course.LessonIds[1], _second.ContentId, true),
                (_course.LessonIds[2], _third.ContentId, false));

        var list = await _me.GetOkAsync(Routes.Me.Courses);
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("courseId").GetGuid()).Should().Equal(_course.CourseId);
        list.GetProperty("items")[0].GetProperty("completedLessons").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task A_completed_course_has_its_completion_time()
    {
        await _events.PostAsync(Enroll(_course, T0), Finish(_first, T0.AddMinutes(1)), Finish(_second, T0.AddMinutes(2)), Finish(_third, T0.AddMinutes(3)));

        var course = await _me.GetOkAsync($"{Routes.Me.Courses}/{_course.CourseId}");

        course.GetProperty("completedAt").GetDateTimeOffset().Should().Be(T0.AddMinutes(3));
        course.GetProperty("completedLessons").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task Invisible_lesson_contents_are_left_out_and_the_last_lesson_is_null_when_it_is_one_of_them()
    {
        await _events.PostAsync(Enroll(_course, T0), LessonOpened(_course, _course.LessonIds[2], T0.AddMinutes(1)), Finish(_third, T0.AddMinutes(2)));

        await SetContentStateAsync(fixture, _third.VersionId, VersionState.Withdrawn);
        var course = await _me.GetOkAsync($"{Routes.Me.Courses}/{_course.CourseId}");

        course.GetProperty("lessons").EnumerateArray().Select(l => l.GetProperty("lessonId").GetGuid())
            .Should().Equal(_course.LessonIds[0], _course.LessonIds[1]);
        course.GetProperty("totalLessons").GetInt32().Should().Be(2);
        course.GetProperty("completedLessons").GetInt32().Should().Be(0);
        course.NullOrAbsent("lastLessonId").Should().BeTrue();
    }

    [Fact]
    public async Task Not_enrolled_unknown_and_invisible_courses_are_404_and_are_not_listed()
    {
        var fizjo = await SeedCourseAsync(fixture, "kurs-fizjo", [_first.ContentId], experience: "fizjo");
        using var fizjoUser = fixture.User("user-1", experience: "fizjo");
        await fizjoUser.PostAsync(Enroll(fizjo, T0));
        await _events.PostAsync(Enroll(_course, T0));

        await (await _me.GetAsync($"{Routes.Me.Courses}/{fizjo.CourseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _me.GetAsync($"{Routes.Me.Courses}/{Guid.NewGuid()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        using var other = fixture.Me("user-2");
        await (await other.GetAsync($"{Routes.Me.Courses}/{_course.CourseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _me.GetOkAsync(Routes.Me.Courses)).GetProperty("items").GetArrayLength().Should().Be(1);

        await SetCourseVersionStateAsync(fixture, _course.CourseVersionId, VersionState.Withdrawn);

        await (await _me.GetAsync($"{Routes.Me.Courses}/{_course.CourseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _me.GetOkAsync(Routes.Me.Courses)).GetProperty("items").GetArrayLength().Should().Be(0);
        (await EnrollmentAsync(fixture, "user-1", _course.CourseId)).Should().NotBeNull("wiersz zapisu zostaje");

        await AddCourseVersionAsync(fixture, _course.CourseId, 2, [_first.ContentId]);
        (await _me.GetOkAsync($"{Routes.Me.Courses}/{_course.CourseId}")).GetProperty("totalLessons").GetInt32()
            .Should().Be(3, "lekcje pochodzą z wersji zapisu, widoczność kursu z obecnie opublikowanej");
    }

    [Fact]
    public async Task A_course_without_a_version_in_the_request_language_is_404()
    {
        await _events.PostAsync(Enroll(_course, T0));
        using var en = fixture.Me("user-1", language: "en");

        await (await en.GetAsync($"{Routes.Me.Courses}/{_course.CourseId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await en.GetOkAsync(Routes.Me.Courses)).GetProperty("items").GetArrayLength().Should().Be(0);
    }
}
