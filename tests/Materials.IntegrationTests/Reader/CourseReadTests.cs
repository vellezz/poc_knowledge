using System.Net;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Domain.Common;
using Materials.Domain.Tests.Markup;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Reader;

[Collection("app")]
public class CourseReadTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.Reader();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<(Guid CourseId, Guid VersionId)> PublishCourseAsync(string name, SaveCourseVersionInput command, string language = "pl")
    {
        var (courseId, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, name, language);
        await SaveCourseOkAsync(_operator, versionId, rowVersion, command);
        await CourseThroughAsync(_operator, versionId);
        return (courseId, versionId);
    }

    [Fact]
    public async Task The_course_detail_carries_the_blocks_of_its_body_the_terms_and_media_used_and_no_markdown()
    {
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon snu.");
        var (lesson, _) = await PublishAsync(_operator, "lekcja", Publishable("Lekcja"));
        var (courseId, _) = await PublishCourseAsync("kurs", Publishable(Module("Moduł", lesson)) with
        {
            BodyMarkdown = $"## O kursie {{#h1}}\n\nPoznasz [melatoninę](term:melatonina).\n\n![Fazy snu](media:{SampleIds.FazySnu})",
        });

        var response = await _reader.GetAsync($"{Routes.Catalog.Courses}/{courseId}", Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var course = System.Text.Json.JsonDocument.Parse(text).RootElement;

        course.GetProperty("bodySchemaVersion").GetInt32().Should().Be(1);
        var blocks = course.GetProperty("body").GetProperty("blocks").EnumerateArray().ToList();
        blocks.Select(b => b.GetProperty("type").GetString()).Should().Equal("heading", "paragraph", "image");
        blocks[0].GetProperty("id").GetString().Should().Be("h1");
        course.GetProperty("terms").EnumerateArray().Select(t => (t.GetProperty("code").GetString(), t.GetProperty("name").GetString(), t.GetProperty("definition").GetString()))
            .Should().Equal(("melatonina", "Melatonina", "Hormon snu."));
        course.GetProperty("mediaCodes").EnumerateArray().Select(m => m.GetString()).Should().Equal(SampleIds.FazySnu);
        text.Should().NotContainEquivalentOf("markdown").And.NotContain("](term:").And.NotContain("{#h1}");
    }

    [Fact]
    public async Task The_course_detail_lists_modules_in_order_with_visible_lessons_and_stable_lesson_ids()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        var (b, _) = await PublishAsync(_operator, "b", Publishable("B"));
        var (fizjo, _) = await PublishAsync(_operator, "fizjo", Publishable("Fizjo", "Treść.", "fizjo"));
        var (fizjo2, _) = await PublishAsync(_operator, "fizjo-2", Publishable("Fizjo 2", "Treść.", "fizjo"));
        var (c, _) = await PublishAsync(_operator, "c", Publishable("C"));
        var (courseId, versionId) = await PublishCourseAsync("kurs", Publishable(
            Module("Pierwszy", b, a),
            Module("Tylko fizjo", fizjo),
            Module("Trzeci", fizjo2, c)) with
        {
            Title = "Kurs snu", Summary = "O śnie", DurationSec = 3600, Level = "basic", AgeBand = "adult", Tags = ["sen"],
        });

        var course = await _reader.ReadOkAsync($"{Routes.Catalog.Courses}/{courseId}");

        var summary = course.GetProperty("summary");
        summary.GetProperty("id").GetGuid().Should().Be(courseId);
        summary.GetProperty("courseVersionId").GetGuid().Should().Be(versionId);
        summary.GetProperty("language").GetString().Should().Be("pl");
        summary.GetProperty("title").GetString().Should().Be("Kurs snu");
        summary.GetProperty("summary").GetString().Should().Be("O śnie");
        summary.GetProperty("durationSec").GetInt32().Should().Be(3600);
        summary.GetProperty("level").GetString().Should().Be("basic");
        summary.GetProperty("ageBand").GetString().Should().Be("adult");
        summary.GetProperty("tags").EnumerateArray().Single().GetProperty("name").GetString().Should().Be("Sen");
        summary.GetProperty("publishedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        summary.GetProperty("lessonCount").GetInt32().Should().Be(3);

        var modules = course.GetProperty("modules").EnumerateArray().ToList();
        modules.Select(m => m.GetProperty("title").GetString()).Should().Equal("Pierwszy", "Trzeci");
        var lessons = modules.Select(m => m.GetProperty("lessons").EnumerateArray().Select(l => l.GetProperty("content").GetProperty("id").GetGuid()).ToList()).ToList();
        lessons[0].Should().Equal(b, a);
        lessons[1].Should().Equal(c);

        var stored = await LoadCourseVersionAsync(fixture, versionId);
        var storedLessons = stored.Modules.SelectMany(m => m.Lessons).ToDictionary(l => l.ContentId, l => l.Id);
        foreach (var lesson in modules.SelectMany(m => m.GetProperty("lessons").EnumerateArray()))
        {
            lesson.GetProperty("lessonId").GetGuid().Should().Be(storedLessons[lesson.GetProperty("content").GetProperty("id").GetGuid()]);
            lesson.GetProperty("content").GetProperty("title").GetString().Should().NotBeNull();
        }
    }

    [Fact]
    public async Task The_course_list_has_summaries_filters_and_sorting()
    {
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        var (fizjo, _) = await PublishAsync(_operator, "fizjo", Publishable("Fizjo", "Treść.", "fizjo"));
        await PublishCourseAsync("zolw", Publishable(Module("M", a, fizjo)) with { Title = "Żółw", Level = "basic", AgeBand = "adult", Tags = ["sen"] });
        await PublishCourseAsync("lab", Publishable(Module("M", a)) with { Title = "Łabędź", Level = "advanced", AgeBand = "adult" });
        await PublishCourseAsync("kot", Publishable(Module("M", a)) with { Title = "Kot", Level = "basic", AgeBand = "teen" });
        await PublishCourseAsync("fizjo-kurs", Publishable(Module("M", a)) with { Title = "Fizjo", Experiences = ["fizjo"] });

        var list = await _reader.ReadOkAsync(Routes.Catalog.Courses);
        list.Items().Names().Should().Equal("kot", "lab", "zolw");
        var zolw = list.Items().Last();
        zolw.GetProperty("lessonCount").GetInt32().Should().Be(1);
        zolw.GetProperty("courseVersionId").GetGuid().Should().NotBeEmpty();
        zolw.GetProperty("tags").EnumerateArray().Single().GetProperty("code").GetString().Should().Be("sen");

        (await _reader.ReadOkAsync($"{Routes.Catalog.Courses}?sort=title")).Items().Names().Should().Equal("kot", "lab", "zolw");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Courses}?tag=sen")).Items().Names().Should().Equal("zolw");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Courses}?level=basic")).Items().Names().Should().BeEquivalentTo("zolw", "kot");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Courses}?ageBand=adult&level=basic")).Items().Names().Should().Equal("zolw");

        var pages = await _reader.WalkAsync($"{Routes.Catalog.Courses}?sort=title&limit=1");
        pages.SelectMany(p => p).Names().Should().Equal("kot", "lab", "zolw");
        pages.Should().HaveCount(3);
    }

    [Theory]
    [InlineData($"{Routes.Catalog.Courses}?sort=popular", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Courses}?limit=51", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.Courses}?cursor=zly", "invalid_cursor")]
    public async Task Bad_course_list_parameters_are_400(string url, string code)
        => await (await _reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);

    [Fact]
    public async Task A_course_whose_lessons_are_all_invisible_stays_visible_with_no_modules()
    {
        var (fizjo, _) = await PublishAsync(_operator, "fizjo", Publishable("Fizjo", "Treść.", "fizjo"));
        var (courseId, _) = await PublishCourseAsync("kurs", Publishable(Module("M", fizjo)));

        var course = await _reader.ReadOkAsync($"{Routes.Catalog.Courses}/{courseId}");
        course.GetProperty("modules").GetArrayLength().Should().Be(0);
        course.GetProperty("summary").GetProperty("lessonCount").GetInt32().Should().Be(0);
    }

    public static TheoryData<string> HiddenCourses => ["other_experience", "other_language", "draft", "withdrawn", "deleted"];

    [Theory]
    [MemberData(nameof(HiddenCourses))]
    public async Task An_invisible_course_is_absent_from_the_list_and_404_in_details(string scenario)
    {
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        await PublishCourseAsync("widoczny", Publishable(Module("M", a)));
        Guid hidden;
        switch (scenario)
        {
            case "other_experience":
                (hidden, _) = await PublishCourseAsync("ukryty", Publishable(Module("M", a)) with { Experiences = ["fizjo"] });
                break;
            case "other_language":
                await PublishContentVersionAsync(_operator, a, "en");
                (hidden, _) = await PublishCourseAsync("ukryty", Publishable(Module("M", a)), "en");
                break;
            case "draft":
                (hidden, var draft, var rowVersion) = await CreateCourseDraftAsync(_operator, "ukryty");
                await SaveCourseOkAsync(_operator, draft, rowVersion, Publishable(Module("M", a)));
                break;
            case "withdrawn":
                (hidden, var version) = await PublishCourseAsync("ukryty", Publishable(Module("M", a)));
                await CourseTransitionOkAsync(_operator, version, "withdrawn");
                break;
            default:
                (hidden, _) = await PublishCourseAsync("ukryty", Publishable(Module("M", a)));
                (await _operator.DeleteAsync($"{Routes.Editorial.Courses}/{hidden}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
                break;
        }

        (await _reader.ReadOkAsync(Routes.Catalog.Courses)).Items().Names().Should().Equal("widoczny");
        (await _reader.ReadOkAsync($"{Routes.Catalog.Courses}?sort=title")).Items().Names().Should().Equal("widoczny");
        await (await _reader.GetAsync($"{Routes.Catalog.Courses}/{hidden}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task The_course_detail_has_no_etag_or_cache_headers()
    {
        var (a, _) = await PublishAsync(_operator, "a", Publishable("A"));
        var (courseId, _) = await PublishCourseAsync("kurs", Publishable(Module("M", a)));

        var response = await _reader.GetAsync($"{Routes.Catalog.Courses}/{courseId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag.Should().BeNull();
        response.Headers.CacheControl.Should().BeNull();
        response.Headers.Vary.Should().BeEmpty();
    }

    [Fact]
    public async Task Course_lessons_are_read_without_a_query_per_lesson()
    {
        var lessons = await InsertManyPublishedAsync(fixture, "l", 12);
        var courseId = await CreateCourseAsync(_operator, "kurs");
        await InsertCourseVersionAsync(fixture, courseId, "pl", 1, VersionState.Published, [.. lessons]);

        var counted = await CommandCounter.CountAsync(fixture, client => client.ReadOkAsync($"{Routes.Catalog.Courses}/{courseId}"));
        counted.Result.GetProperty("modules").EnumerateArray().Single().GetProperty("lessons").GetArrayLength().Should().Be(12);
        counted.Commands.Should().BeLessThanOrEqualTo(8);
    }
}
