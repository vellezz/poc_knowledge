using System.Net;
using System.Net.Http.Json;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Wyścigi zapisu, publikacji i usunięcia kursu jako niezmienniki przy współbieżności optymistycznej: jeden zwycięzca,
/// jedno zdarzenie, żadnej odpowiedzi 5xx, nigdy dwóch opublikowanych wersji linii ani opublikowanej wersji usuniętego kursu.
/// </summary>
[Collection("app")]
public class CourseConcurrencyTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private const int Parallel = 8;

    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-1"));
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        await AddTagAsync(fixture, "a");
        await AddTagAsync(fixture, "b");
    }

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private static SaveCourseVersionCommand CommandFor(string who) => CourseCommand($"Kurs {who}") with { Tags = [who] };

    [Fact]
    public async Task Two_parallel_saves_with_the_same_if_match_give_one_success_and_one_409()
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);

        var responses = await Task.WhenAll(
            SaveCourseAsync(_author, versionId, rowVersion, CommandFor("a")),
            SaveCourseAsync(_author, versionId, rowVersion, CommandFor("b")));

        responses.Select(r => r.StatusCode).Order().Should().Equal(HttpStatusCode.OK, HttpStatusCode.Conflict);
        await responses.Single(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBeProblemAsync(HttpStatusCode.Conflict, "concurrency_conflict");
        var version = await LoadCourseVersionAsync(fixture, versionId);
        version.Tags.Should().ContainSingle();
        version.Title.Should().Be($"Kurs {version.Tags.Single().TagCode}", "zapis jest całościowy, nie mieszany");
    }

    [Fact]
    public async Task A_course_publication_sent_in_parallel_publishes_once_with_one_event()
    {
        var lesson = await PublishedContentAsync(_operator, "lekcja");
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("Moduł", lesson)));
        await CourseThroughAsync(_operator, versionId, "approved");

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(_ => CourseTransitionAsync(_operator, versionId, "published")));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
        (await CourseStateAsync(fixture, versionId)).Should().Be(VersionState.Published);
        (await OutboxAsync<CoursePublished>(fixture)).Should().ContainSingle();
    }

    [Fact]
    public async Task A_course_publication_racing_a_course_deletion_never_leaves_a_published_version_of_a_deleted_course()
    {
        var lesson = await PublishedContentAsync(_operator, "lekcja");
        for (var round = 0; round < 6; round++)
        {
            var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_author, $"kurs-{round}");
            await SaveCourseOkAsync(_author, versionId, rowVersion, Publishable(Module("Moduł", lesson)));
            await CourseThroughAsync(_operator, versionId, "approved");

            var responses = await Task.WhenAll(
                CourseTransitionAsync(_operator, versionId, "published"),
                _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct));

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
            var deleted = await fixture.WithTestDbAsync(db => db.Courses.IgnoreQueryFilters().Where(c => c.Id == courseId).Select(c => c.IsDeleted).SingleAsync(Ct));
            var state = await CourseStateAsync(fixture, versionId);
            (deleted && state == VersionState.Published).Should().BeFalse("usunięcie zdejmuje opublikowaną wersję albo publikacja przegrywa");
        }
    }

    [Theory]
    [InlineData(Parallel)]
    public async Task The_same_course_transition_sent_in_parallel_changes_the_state_exactly_once(int parallel)
    {
        var (_, versionId, _) = await CreateCourseDraftAsync(_author);

        var responses = await Task.WhenAll(Enumerable.Range(0, parallel).Select(_ => CourseTransitionAsync(_operator, versionId, "in_review")));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
        (await CourseLogsAsync(fixture, versionId)).Count(l => l.ToState == VersionState.InReview).Should().Be(1);
    }

    [Fact]
    public async Task A_course_save_or_a_new_version_racing_a_delete_never_fails_with_5xx()
    {
        for (var round = 0; round < 6; round++)
        {
            var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_author, $"kurs-{round}");

            var responses = await Task.WhenAll(
                SaveCourseAsync(_author, versionId, rowVersion, CommandFor("a")),
                CreateCourseVersionResponseAsync(courseId, "en"),
                _operator.DeleteAsync($"{Routes.Editorial.Courses}/{courseId}", Ct));

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
        }
    }

    private Task<HttpResponseMessage> CreateCourseVersionResponseAsync(Guid courseId, string language)
        => _author.PostAsJsonAsync($"{Routes.Editorial.Courses}/{courseId}/versions", new { language }, Ct);
}
