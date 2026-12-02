using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bff.Tests.Infrastructure;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// ETag / 304 / <c>Cache-Control</c> / <c>Vary</c> szczegółów materiału i kursu — przeniesione z testów serwisu sprzed
/// R4b (<c>ContentReadTests</c>, <c>CourseReadTests</c>, commit <c>b7ee04d</c>); teraz liczy je BFF z własnej odpowiedzi.
/// </summary>
[Collection("bff")]
public class ReaderETagTests(BffAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.Service.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.MentalClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"));

    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    private const string DetailBody = """
        ## Sen {#s1}

        Za zasypianie odpowiada [melatonina](term:melatonina).
        """;

    private async Task<Guid> PublishDetailedAsync()
    {
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon snu.");
        await PutTermAsync(_operator, "kofeina", "pl", "Kofeina", "Nieużyta w treści.");
        var (contentId, _) = await PublishAsync(_operator, "sen", Publishable("Sen", DetailBody));
        return contentId;
    }

    private Task<HttpResponseMessage> GetAsync(string url, string? ifNoneMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (ifNoneMatch is not null)
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
        return _reader.SendAsync(request, Ct);
    }

    // Port: ContentReadTests.The_detail_has_a_strong_etag_and_cache_headers_and_a_matching_if_none_match_is_304_without_body
    [Fact]
    public async Task The_detail_has_a_strong_etag_and_cache_headers_and_a_matching_if_none_match_is_304_without_body()
    {
        await PublishDetailedAsync();

        var first = await GetAsync($"{BffRoutes.Contents}/sen", null);
        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync(Ct));
        var etag = first.Headers.ETag;
        etag.Should().NotBeNull();
        etag!.IsWeak.Should().BeFalse();
        etag.Tag.Should().MatchRegex("^\"[0-9a-f]{32}\"$");
        first.Headers.CacheControl!.Private.Should().BeTrue();
        first.Headers.CacheControl.NoCache.Should().BeTrue();
        first.Headers.Vary.Should().Contain("Accept-Language").And.Contain("Authorization");

        // ETag to skrót ciała odpowiedzi BFF-a (pierwsze 16 bajtów SHA-256).
        var body = await first.Content.ReadAsByteArrayAsync(Ct);
        etag.Tag.Should().Be($"\"{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(body).AsSpan(0, 16))}\"");

        var again = await GetAsync($"{BffRoutes.Contents}/sen", null);
        again.Headers.ETag!.Tag.Should().Be(etag.Tag, "ta sama odpowiedź ma ten sam ETag");

        var notModified = await GetAsync($"{BffRoutes.Contents}/sen", etag.Tag);
        notModified.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await notModified.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
        notModified.Headers.ETag!.Tag.Should().Be(etag.Tag);
        notModified.Headers.CacheControl!.NoCache.Should().BeTrue();
        notModified.Headers.CacheControl.Private.Should().BeTrue();
        notModified.Headers.Vary.Should().Contain("Accept-Language").And.Contain("Authorization");

        (await GetAsync($"{BffRoutes.Contents}/sen", "*")).StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await GetAsync($"{BffRoutes.Contents}/sen", $"\"inny\", {etag.Tag}")).StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await GetAsync($"{BffRoutes.Contents}/sen", $"W/{etag.Tag}")).StatusCode.Should().Be(HttpStatusCode.NotModified, "porównanie słabe");
        (await GetAsync($"{BffRoutes.Contents}/sen", "\"inny\"")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // Port: ContentReadTests.Publishing_a_new_version_changes_the_etag
    [Fact]
    public async Task Publishing_a_new_version_changes_the_etag()
    {
        var contentId = await PublishDetailedAsync();
        var etag = (await GetAsync($"{BffRoutes.Contents}/sen", null)).Headers.ETag!.Tag;

        await PublishVersionAsync(_operator, contentId, Publishable("Sen, wydanie 2"));

        var response = await GetAsync($"{BffRoutes.Contents}/sen", etag);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.Should().NotBe(etag);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("summary").GetProperty("title").GetString().Should().Be("Sen, wydanie 2");
    }

    // Port: ContentReadTests.Changing_the_definition_of_a_used_term_changes_the_etag
    [Fact]
    public async Task Changing_the_definition_of_a_used_term_changes_the_etag()
    {
        await PublishDetailedAsync();
        var etag = (await GetAsync($"{BffRoutes.Contents}/sen", null)).Headers.ETag!.Tag;

        await PutTermAsync(_operator, "kofeina", "pl", "Kofeina", "Nieużyte pojęcie nie zmienia odpowiedzi.");
        (await GetAsync($"{BffRoutes.Contents}/sen", etag)).StatusCode.Should().Be(HttpStatusCode.NotModified);

        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Nowa definicja.");
        var response = await GetAsync($"{BffRoutes.Contents}/sen", etag);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.Should().NotBe(etag);
    }

    // Port: CourseReadTests.The_course_detail_has_an_etag_and_answers_304_until_a_lesson_changes
    [Fact]
    public async Task The_course_detail_has_an_etag_and_answers_304_until_a_lesson_changes()
    {
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        await PublishCourseAsync("kurs", Publishable(Module("M", a)));

        var first = await GetAsync($"{BffRoutes.Courses}/kurs", null);
        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync(Ct));
        var etag = first.Headers.ETag!.Tag;
        first.Headers.CacheControl!.Private.Should().BeTrue();
        first.Headers.CacheControl.NoCache.Should().BeTrue();
        first.Headers.Vary.Should().Contain("Accept-Language").And.Contain("Authorization");

        var notModified = await GetAsync($"{BffRoutes.Courses}/kurs", etag);
        notModified.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await notModified.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();

        await PublishVersionAsync(_operator, a, Publishable("A, wydanie 2"));
        var response = await GetAsync($"{BffRoutes.Courses}/kurs", etag);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.Should().NotBe(etag);
    }

    [Fact]
    public async Task A_problem_from_the_service_has_no_etag_and_no_cache_headers()
    {
        var response = await GetAsync($"{BffRoutes.Contents}/nie-ma", "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        response.Headers.ETag.Should().BeNull();
        response.Headers.CacheControl.Should().BeNull();
    }

    [Fact]
    public async Task Lists_have_no_etag()
    {
        await PublishDetailedAsync();

        var response = await GetAsync(BffRoutes.Contents, "*");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag.Should().BeNull();
    }

    private async Task PublishCourseAsync(string slug, SaveCourseVersionCommand command)
    {
        var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, slug, "pl");
        await SaveCourseOkAsync(_operator, versionId, rowVersion, command);
        await CourseThroughAsync(_operator, versionId);
    }
}
