using System.Text.Json;
using Materials.Catalog.Application.Features.Courses;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Materials.Tests.Integration.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Catalog.CourseApi;

namespace Materials.Tests.Integration.Catalog;

/// <summary>
/// Sprawdzenie uprawnień w domenie (druga linia za polityką endpointu): komendy zapisu szkicu i usunięcia wysłane wprost
/// do prawdziwych handlerów (przez <see cref="ISender"/>, z bazą) bez uprawnienia <c>write</c> / <c>delete</c> kończą się
/// 403 <c>forbidden</c> i niczego nie zmieniają — ani treści i <c>rowVersion</c> wersji, ani usunięcia rodzica, ani outboxa.
/// </summary>
[Collection("app")]
public class HandlerPermissionTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    /// <summary>Wszystko oprócz zapisu.</summary>
    private static readonly EditorialGrants WithoutWrite = new(Write: false, Review: true, Publish: true, Delete: true);

    /// <summary>Wszystko oprócz usunięcia.</summary>
    private static readonly EditorialGrants WithoutDelete = new(Write: true, Review: true, Publish: true, Delete: false);

    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<Result<T>> SendAsync<T>(IRequest<Result<T>> request)
    {
        await using var scope = fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, Ct);
    }

    private Task<int> OutboxCountAsync() => fixture.WithCatalogAsync(db => db.Set<OutboxMessage>().CountAsync(Ct));

    private static void ShouldBeForbidden<T>(Result<T> result)
    {
        result.IsSuccess.Should().BeFalse();
        result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
        result.Failure.Code.Should().Be("forbidden");
    }

    [Fact]
    public async Task Saving_a_content_draft_without_write_is_forbidden_and_changes_nothing()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_operator, "sen");
        var before = await SnapshotAsync(fixture, versionId);
        var outbox = await OutboxCountAsync();

        var result = await SendAsync(new SaveVersion(versionId, Convert.FromBase64String(rowVersion),
            Command("Nowa treść.", "Nowy tytuł"), "autor-1", WithoutWrite));

        ShouldBeForbidden(result);
        (await SnapshotAsync(fixture, versionId)).Should().Be(before, "treść, kolekcje, rowVersion i UpdatedAt rodzica bez zmian");
        (await OutboxCountAsync()).Should().Be(outbox);

        // Ta sama komenda z uprawnieniem przechodzi (test nie przechodzi „przypadkiem”).
        (await SendAsync(new SaveVersion(versionId, Convert.FromBase64String(rowVersion),
            Command("Nowa treść.", "Nowy tytuł"), "autor-1", WithoutWrite with { Write = true }))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Saving_a_course_draft_without_write_is_forbidden_and_changes_nothing()
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, "kurs");
        var before = await CourseSnapshotAsync(courseId, versionId);
        var outbox = await OutboxCountAsync();

        var result = await SendAsync(new SaveCourseVersion(versionId, Convert.FromBase64String(rowVersion),
            CourseCommand("Nowy kurs"), "autor-1", WithoutWrite));

        ShouldBeForbidden(result);
        (await CourseSnapshotAsync(courseId, versionId)).Should().Be(before);
        (await OutboxCountAsync()).Should().Be(outbox);

        (await SendAsync(new SaveCourseVersion(versionId, Convert.FromBase64String(rowVersion),
            CourseCommand("Nowy kurs"), "autor-1", WithoutWrite with { Write = true }))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Deleting_a_content_without_delete_is_forbidden_claims_nothing_and_withdraws_nothing()
    {
        var contentId = await PublishedContentAsync(_operator, "opublikowany");
        var before = await ContentRowAsync(contentId);
        var outbox = await OutboxCountAsync();

        var result = await SendAsync(new DeleteContent(contentId, "operator-1", WithoutDelete));

        ShouldBeForbidden(result);
        (await ContentRowAsync(contentId)).Should().Be(before, "bez zajęcia: IsDeleted i UpdatedAt bez zmian, wersja dalej opublikowana");
        (await OutboxCountAsync()).Should().Be(outbox, "bez ContentWithdrawn");

        (await SendAsync(new DeleteContent(contentId, "operator-1", WithoutDelete with { Delete = true }))).IsSuccess.Should().BeTrue();
        (await OutboxCountAsync()).Should().BeGreaterThan(outbox);
    }

    [Fact]
    public async Task Deleting_a_course_without_delete_is_forbidden_claims_nothing_and_withdraws_nothing()
    {
        var lesson = await PublishedContentAsync(_operator, "lekcja");
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, "kurs");
        await SaveCourseOkAsync(_operator, versionId, rowVersion, Publishable(Module("Moduł", lesson)));
        await CourseThroughAsync(_operator, versionId);
        var before = await CourseSnapshotAsync(courseId, versionId);
        var outbox = await OutboxCountAsync();

        var result = await SendAsync(new DeleteCourse(courseId, "operator-1", WithoutDelete));

        ShouldBeForbidden(result);
        (await CourseSnapshotAsync(courseId, versionId)).Should().Be(before, "bez zajęcia: IsDeleted i UpdatedAt bez zmian, wersja dalej opublikowana");
        (await OutboxCountAsync()).Should().Be(outbox, "bez CourseWithdrawn");

        (await SendAsync(new DeleteCourse(courseId, "operator-1", WithoutDelete with { Delete = true }))).IsSuccess.Should().BeTrue();
        (await OutboxCountAsync()).Should().BeGreaterThan(outbox);
    }

    /// <summary>Wiersz materiału i stany jego wersji (z usuniętymi włącznie).</summary>
    private Task<string> ContentRowAsync(Guid contentId)
        => fixture.WithCatalogAsync(async db =>
        {
            var content = await db.Contents.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == contentId, Ct);
            var versions = await db.ContentVersions.AsNoTracking().Where(v => v.ContentId == contentId)
                .OrderBy(v => v.Id).Select(v => new { v.Id, v.State, v.RowVersion }).ToListAsync(Ct);
            return JsonSerializer.Serialize(new { content.IsDeleted, content.UpdatedAt, versions });
        });

    /// <summary>Wiersz kursu i jego wersja (tytuł, stan, <c>rowVersion</c>, moduły).</summary>
    private Task<string> CourseSnapshotAsync(Guid courseId, Guid versionId)
        => fixture.WithCatalogAsync(async db =>
        {
            var course = await db.Courses.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == courseId, Ct);
            var version = await LoadCourseVersionAsync(fixture, versionId);
            return JsonSerializer.Serialize(new
            {
                course.IsDeleted, course.UpdatedAt, version.Title, version.State, RowVersion = Convert.ToBase64String(version.RowVersion),
                Modules = version.Modules.OrderBy(m => m.Order).Select(m => new { m.Title, Lessons = m.Lessons.OrderBy(l => l.Order).Select(l => l.ContentId) }),
            });
        });
}
