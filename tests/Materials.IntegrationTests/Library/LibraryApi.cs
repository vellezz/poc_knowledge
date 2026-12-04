using System.Net;
using System.Text.Json;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Infrastructure.Persistence;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;

namespace Materials.IntegrationTests.Library;

internal sealed record SeededCourse(Guid CourseId, Guid CourseVersionId, IReadOnlyList<Guid> LessonIds, string Language = "pl");

internal static class LibraryApi
{
    public static Task<SeededContent> SeedRuleAsync(
        MaterialsAppFixture fixture, string slug, int? percent, int? minSec, Guid[]? quizzes = null,
        string language = "pl", string experience = "mental")
        => fixture.WithTestDbAsync(async db =>
        {
            var content = db.Seed<Content>(new { Slug = slug, Type = ContentType.Article, CreatedAt = T0, UpdatedAt = T0 });
            var version = AddVersion(db, content.Id.Value, language, VersionState.Published, true, null, experience, quizzes ?? [], percent, minSec, title: slug);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(content.Id.Value, version.Id.Value, language);
        });

    public static Task<SeededContent> AddLanguageAsync(
        MaterialsAppFixture fixture, Guid contentId, string language, int? percent = 80, int? minSec = null, string experience = "mental",
        int versionNo = 1)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = AddVersion(db, contentId, language, VersionState.Published, true, null, experience, [], percent, minSec, versionNo);
            await db.SaveChangesAsync(Ct);
            return new SeededContent(contentId, version.Id.Value, language);
        });

    public static Task<SeededCourse> SeedCourseAsync(
        MaterialsAppFixture fixture, string slug, Guid[] lessonContentIds, string experience = "mental", string language = "pl",
        VersionState state = VersionState.Published, bool everPublished = true)
        => fixture.WithTestDbAsync(async db =>
        {
            var course = db.Seed<Course>(new { Slug = slug, CreatedAt = T0, UpdatedAt = T0 });
            var (version, lessons) = AddCourseVersion(db, course.Id.Value, 1, language, experience, state, everPublished, lessonContentIds);
            await db.SaveChangesAsync(Ct);
            return new SeededCourse(course.Id.Value, version.Id.Value, lessons, language);
        });

    public static Task<SeededCourse> AddCourseVersionAsync(
        MaterialsAppFixture fixture, Guid courseId, int versionNo, Guid[] lessonContentIds, string language = "pl",
        string experience = "mental", VersionState state = VersionState.Published)
        => fixture.WithTestDbAsync(async db =>
        {
            var (version, lessons) = AddCourseVersion(db, courseId, versionNo, language, experience, state, true, lessonContentIds);
            await db.SaveChangesAsync(Ct);
            return new SeededCourse(courseId, version.Id.Value, lessons, language);
        });

    private static (CourseVersion Version, Guid[] Lessons) AddCourseVersion(
        MaterialsDbContext db, Guid courseId, int versionNo, string language, string experience, VersionState state, bool everPublished,
        Guid[] lessonContentIds)
    {
        var version = db.Seed<CourseVersion>(new
        {
            CourseId = courseId, Language = language, VersionNo = versionNo, State = state,
            Title = $"Kurs {versionNo}", PublishedAt = everPublished ? T0 : (DateTimeOffset?)null,
        });
        db.Seed<CourseExperience>(new { VersionId = version.Id, Code = experience });
        var module = db.Seed<CourseModule>(new { VersionId = version.Id, Order = 0, Title = "Moduł" });
        var lessons = lessonContentIds
            .Select((id, i) => db.Seed<Lesson>(new { CourseModuleId = module.Id, Order = i, ContentId = id }))
            .ToList();
        return (version, [.. lessons.Select(l => l.Id.Value)]);
    }

    public static Task SetContentStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state)
        => fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.Id == ContentVersionId.From(versionId))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state), Ct));

    public static Task SetDeletedAsync(MaterialsAppFixture fixture, Guid contentId, bool deleted = true)
        => fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Where(c => c.Id == ContentId.From(contentId))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, deleted), Ct));

    public static Task SetCourseVersionStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state)
        => fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == CourseVersionId.From(versionId))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state), Ct));

    public static Ev Enroll(SeededCourse course, DateTimeOffset at, Guid? courseVersionId = null, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "course_enrolled", at, CourseId: course.CourseId, CourseVersionId: courseVersionId ?? course.CourseVersionId);

    public static Ev CourseFavorite(SeededCourse course, DateTimeOffset at, bool added = true, Guid? id = null)
        => new(id ?? Guid.NewGuid(), added ? "course_favorite_added" : "course_favorite_removed", at, CourseId: course.CourseId);

    public static Ev LessonOpened(SeededCourse course, Guid lessonId, DateTimeOffset at, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "lesson_opened", at, CourseId: course.CourseId, LessonId: lessonId);

    public static Ev Finish(SeededContent content, DateTimeOffset at, Guid? id = null)
        => Progress(content, at, percent: 100, delta: 60, id: id);

    public static async Task<Result> CompleteQuizAsync(
        MaterialsAppFixture fixture, string userId, Guid quizId, DateTimeOffset at, WebApplicationFactory<Program>? host = null)
    {
        var result = await fixture.SendAsSystemAsync(new RecordQuizCompletionCommand(userId, quizId, at), host);
        result.IsSuccess.Should().BeTrue();
        return result;
    }

    public static Task<Enrollment?> EnrollmentAsync(MaterialsAppFixture fixture, string userId, Guid courseId)
        => fixture.WithTestDbAsync(db => db.Enrollments.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == UserId.Create(userId).Ok() && e.CourseId == courseId, Ct));

    public static Task<ContentProgress?> StateOrNullAsync(MaterialsAppFixture fixture, string userId, Guid contentId)
        => fixture.WithTestDbAsync(db => db.ContentProgresses.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == UserId.Create(userId).Ok() && s.ContentId == contentId, Ct));

    public static Task<List<QuizCompletion>> QuizzesAsync(MaterialsAppFixture fixture, string userId)
        => fixture.WithTestDbAsync(db => db.QuizCompletions.AsNoTracking().Where(q => q.UserId == UserId.Create(userId).Ok()).ToListAsync(Ct));

    public static HttpClient Me(this MaterialsAppFixture fixture, string userId = "user-1", string experience = "mental", string language = "pl")
        => fixture.CreateClient(TestIdentity.Reader(userId, experience, language));

    public static async Task<JsonElement> GetOkAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement;
    }

    public static bool NullOrAbsent(this JsonElement element, string name)
        => !element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null;

    public static List<Guid> ContentIds(this JsonElement page)
        => [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("content").GetProperty("id").GetGuid())];

    public static async Task<List<List<Guid>>> WalkMeAsync(this HttpClient client, string url)
    {
        var pages = new List<List<Guid>>();
        string? cursor = null;
        do
        {
            var separator = url.Contains('?') ? '&' : '?';
            var page = await client.GetOkAsync(cursor is null ? url : $"{url}{separator}cursor={Uri.EscapeDataString(cursor)}");
            pages.Add(page.ContentIds());
            cursor = page.TryGetProperty("nextCursor", out var next) && next.ValueKind == JsonValueKind.String ? next.GetString() : null;
        }
        while (cursor is not null && pages.Count < 100);

        return pages;
    }

    public static async Task<List<JsonElement>> OutboxOfAsync(MaterialsAppFixture fixture, string type, string userId)
        => [.. (await OutboxAsync(fixture, type)).Where(m => m.GetProperty("userId").GetString() == userId)];
}
