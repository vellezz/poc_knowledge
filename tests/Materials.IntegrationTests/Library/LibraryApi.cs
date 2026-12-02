using System.Net;
using System.Text.Json;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Library.Features.Quizzes.RecordQuizCompletion;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Domain.BuildingBlocks;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Library.ActivityApi;

namespace Materials.IntegrationTests.Library;

/// <summary>Kurs w katalogu (wprost w bazie): wersja i identyfikatory lekcji w kolejności.</summary>
internal sealed record SeededCourse(Guid CourseId, Guid CourseVersionId, IReadOnlyList<Guid> LessonIds, string Language = "pl");

/// <summary>Ukończenia, kursy i odczyty „moje”: przygotowanie katalogu, zdarzenia kursów, quizy i odczyt bazy Aktywności.</summary>
internal static class LibraryApi
{
    /// <summary>Opublikowany materiał z zadanym warunkiem ukończenia (próg czytania i/lub quizy).</summary>
    public static Task<SeededContent> SeedRuleAsync(
        MaterialsAppFixture fixture, string slug, int? percent, int? minSec, Guid[]? quizzes = null,
        string language = "pl", string experience = "mental")
        => fixture.WithTestDbAsync(async db =>
        {
            var content = new ContentRow
            {
                Id = Guid.CreateVersion7(), Slug = slug, Type = ContentType.Article, CreatedAt = T0, UpdatedAt = T0,
            };
            db.Contents.Add(content);
            var version = AddVersion(db, content.Id, language, VersionState.Published, true, null, experience, quizzes ?? [], percent, minSec);
            version.Title = slug;
            await db.SaveChangesAsync(Ct);
            return new SeededContent(content.Id, version.Id, language);
        });

    /// <summary>Opublikowana wersja w innym języku istniejącego materiału z zadanym warunkiem (domyślnie 80%, bez czasu).</summary>
    public static Task<SeededContent> AddLanguageAsync(
        MaterialsAppFixture fixture, Guid contentId, string language, int? percent = 80, int? minSec = null, string experience = "mental",
        int versionNo = 1)
        => fixture.WithTestDbAsync(async db =>
        {
            var version = AddVersion(db, contentId, language, VersionState.Published, true, null, experience, [], percent, minSec);
            version.VersionNo = versionNo;
            await db.SaveChangesAsync(Ct);
            return new SeededContent(contentId, version.Id, language);
        });

    /// <summary>Kurs z jedną wersją w danym stanie, jednym modułem i lekcjami z podanych materiałów.</summary>
    public static Task<SeededCourse> SeedCourseAsync(
        MaterialsAppFixture fixture, string slug, Guid[] lessonContentIds, string experience = "mental", string language = "pl",
        VersionState state = VersionState.Published, bool everPublished = true)
        => fixture.WithTestDbAsync(async db =>
        {
            var course = new CourseRow { Id = Guid.CreateVersion7(), Slug = slug, CreatedAt = T0, UpdatedAt = T0 };
            db.Courses.Add(course);
            var (version, lessons) = AddCourseVersion(db, course.Id, 1, language, experience, state, everPublished, lessonContentIds);
            await db.SaveChangesAsync(Ct);
            return new SeededCourse(course.Id, version.Id, lessons, language);
        });

    /// <summary>Kolejna wersja kursu (np. nowsza opublikowana po wycofaniu poprzedniej).</summary>
    public static Task<SeededCourse> AddCourseVersionAsync(
        MaterialsAppFixture fixture, Guid courseId, int versionNo, Guid[] lessonContentIds, string language = "pl",
        string experience = "mental", VersionState state = VersionState.Published)
        => fixture.WithTestDbAsync(async db =>
        {
            var (version, lessons) = AddCourseVersion(db, courseId, versionNo, language, experience, state, true, lessonContentIds);
            await db.SaveChangesAsync(Ct);
            return new SeededCourse(courseId, version.Id, lessons, language);
        });

    /// <summary>Dodaje do kontekstu wersję kursu z experience i jednym modułem z lekcjami; zwraca ją i identyfikatory lekcji.</summary>
    private static (CourseVersionRow Version, Guid[] Lessons) AddCourseVersion(
        TestDbContext db, Guid courseId, int versionNo, string language, string experience, VersionState state, bool everPublished,
        Guid[] lessonContentIds)
    {
        var version = new CourseVersionRow
        {
            Id = Guid.CreateVersion7(), CourseId = courseId, Language = language, VersionNo = versionNo, State = state,
            Title = $"Kurs {versionNo}", PublishedAt = everPublished ? T0 : null,
        };
        var module = new CourseModuleRow { Id = Guid.CreateVersion7(), CourseVersionId = version.Id, Order = 0, Title = "Moduł" };
        var lessons = lessonContentIds
            .Select((id, i) => new LessonRow { Id = Guid.CreateVersion7(), CourseModuleId = module.Id, Order = i, ContentId = id })
            .ToList();
        db.CourseVersions.Add(version);
        db.CourseVersionExperiences.Add(new CourseVersionExperienceRow { Id = Guid.CreateVersion7(), VersionId = version.Id, ExperienceCode = experience });
        db.CourseModules.Add(module);
        db.Lessons.AddRange(lessons);
        return (version, [.. lessons.Select(l => l.Id)]);
    }

    public static Task SetContentStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state)
        => fixture.WithTestDbAsync(db => db.ContentVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state), Ct));

    public static Task SetDeletedAsync(MaterialsAppFixture fixture, Guid contentId, bool deleted = true)
        => fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Where(c => c.Id == contentId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, deleted), Ct));

    public static Task SetCourseVersionStateAsync(MaterialsAppFixture fixture, Guid versionId, VersionState state)
        => fixture.WithTestDbAsync(db => db.CourseVersions.Where(v => v.Id == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, state), Ct));

    // --- zdarzenia kursów ---

    public static Ev Enroll(SeededCourse course, DateTimeOffset at, Guid? courseVersionId = null, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "course_enrolled", at, CourseId: course.CourseId, CourseVersionId: courseVersionId ?? course.CourseVersionId);

    public static Ev LessonOpened(SeededCourse course, Guid lessonId, DateTimeOffset at, Guid? id = null)
        => new(id ?? Guid.NewGuid(), "lesson_opened", at, CourseId: course.CourseId, LessonId: lessonId);

    /// <summary>Postęp, który sam spełnia domyślny warunek (90% / 60 s).</summary>
    public static Ev Finish(SeededContent content, DateTimeOffset at, Guid? id = null)
        => Progress(content, at, percent: 100, delta: 60, id: id);

    // --- quizy (komenda konsumenta QuizCompleted, wysłana jak z Workera) ---

    /// <summary>
    /// Jak konsument <c>QuizCompleted</c>: komenda w zakresie z tożsamością systemową (przegrane wyścigi wykonuje ponownie potok),
    /// a ofiara zakleszczenia, która wyczerpała próby potoku, jest ponawiana w nowym zakresie jak ponowienie wiadomości.
    /// </summary>
    public static async Task<Result> CompleteQuizAsync(
        MaterialsAppFixture fixture, string userId, Guid quizId, DateTimeOffset at, WebApplicationFactory<Program>? host = null)
    {
        var command = new RecordQuizCompletion(userId, quizId, at, Guid.NewGuid());
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var result = await fixture.SendAsSystemAsync(command, host);
                result.IsSuccess.Should().BeTrue();
                return result;
            }
            catch (Exception e) when (attempt < 5 && Materials.Infrastructure.Persistence.SqlErrors.IsDeadlockVictim(e))
            {
            }
        }
    }

    // --- odczyt bazy Aktywności ---

    public static Task<EnrollmentRow?> EnrollmentAsync(MaterialsAppFixture fixture, string userId, Guid courseId)
        => fixture.WithTestDbAsync(db => db.Enrollments.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId && e.CourseId == courseId, Ct));

    public static Task<UserContentStateRow?> StateOrNullAsync(MaterialsAppFixture fixture, string userId, Guid contentId)
        => fixture.WithTestDbAsync(db => db.UserContentStates.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId && s.ContentId == contentId, Ct));

    public static Task<List<UserQuizCompletionRow>> QuizzesAsync(MaterialsAppFixture fixture, string userId)
        => fixture.WithTestDbAsync(db => db.UserQuizCompletions.AsNoTracking().Where(q => q.UserId == userId).ToListAsync(Ct));

    // --- API „moje” ---

    public static HttpClient Me(this MaterialsAppFixture fixture, string userId = "user-1", string experience = "mental", string language = "pl")
        => fixture.CreateClient(TestIdentity.Reader(userId, experience, language));

    public static async Task<JsonElement> GetOkAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement;
    }

    /// <summary>Pole ma wartość <c>null</c> albo go nie ma (odpowiedzi czytelnika pomijają pola <c>null</c>).</summary>
    public static bool NullOrAbsent(this JsonElement element, string name)
        => !element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null;

    /// <summary>Identyfikatory materiałów pozycji listy <c>{items: [{content, state}]}</c>.</summary>
    public static List<Guid> ContentIds(this JsonElement page)
        => [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("content").GetProperty("id").GetGuid())];

    /// <summary>Wszystkie strony listy „moje” (kursor po kursorze): materiały każdej strony.</summary>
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

    /// <summary>Wiadomości outboxa Aktywności danego typu z identyfikatorem użytkownika.</summary>
    public static async Task<List<JsonElement>> OutboxOfAsync(MaterialsAppFixture fixture, string type, string userId)
        => [.. (await OutboxAsync(fixture, type)).Where(m => m.GetProperty("userId").GetString() == userId)];
}
