using System.Net;
using System.Net.Http.Json;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Domain.Markup;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Catalog.CourseApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Materials.Tests.Integration.Reader;

/// <summary>
/// Review Focus 4: materiał niewidoczny dla (experience, język) żądania — inne experience, inny język, szkic,
/// wycofany, usunięty — nie wycieka przez żaden endpoint czytelnika: listy, szczegóły, offline, batch,
/// odwołania, synchronizację i kursy.
/// </summary>
[Collection("app")]
public class VisibilityLeakTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private const string QuizBody = """
        Treść z quizem.

        :::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
        :::
        """;

    public static TheoryData<string> Scenarios => ["other_experience", "other_language", "draft", "in_review", "withdrawn", "deleted"];

    /// <summary>Język czytelnika w scenariuszu: przy „innym języku” czyta po angielsku materiał wydany tylko po polsku.</summary>
    private static string ReaderLanguage(string scenario) => scenario == "other_language" ? "en" : "pl";

    private static SaveVersionCommand Command(string title, params string[] experiences)
        => Publishable(title, QuizBody, experiences) with { Tags = ["sen"], AllowOffline = true };

    /// <summary>
    /// Materiału, który quiz sprawdza (rola <c>checks</c>), nie da się usunąć (D11), więc usuwany materiał wskazuje
    /// ten sam quiz z listy „co dalej” z rolą <c>suggests</c>.
    /// </summary>
    private static SaveVersionCommand Deletable(string title)
        => Publishable(title) with
        {
            Tags = ["sen"], AllowOffline = true,
            FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", "suggests", false)],
        };

    /// <summary>Materiał ukryty dla czytelnika (mental, język scenariusza) oraz materiał kontrolny, który ten czytelnik widzi.</summary>
    private async Task<(Guid Hidden, Guid Visible)> ArrangeAsync(string scenario)
    {
        var language = ReaderLanguage(scenario);
        await PutTagAsync(_operator, "sen", "pl", "Sen");
        await PutTagAsync(_operator, "sen", "en", "Sleep");

        var (visible, _) = await PublishAsync(_operator, "widoczny", Command("Widoczny"), language);

        Guid hidden;
        switch (scenario)
        {
            case "other_experience":
                (hidden, _) = await PublishAsync(_operator, "ukryty", Command("Ukryty", "fizjo"));
                break;
            case "other_language":
                (hidden, _) = await PublishAsync(_operator, "ukryty", Command("Ukryty", "mental", "fizjo"), "pl");
                break;
            case "draft":
                hidden = await CreateContentAsync(_operator, "ukryty");
                await DraftVersionAsync(_operator, hidden, Command("Ukryty"));
                break;
            case "in_review":
                hidden = await CreateContentAsync(_operator, "ukryty");
                var reviewed = await DraftVersionAsync(_operator, hidden, Command("Ukryty"));
                await TransitionOkAsync(_operator, reviewed, "in_review");
                await TransitionOkAsync(_operator, reviewed, "approved");
                break;
            case "withdrawn":
                Guid withdrawn;
                (hidden, withdrawn) = await PublishAsync(_operator, "ukryty", Command("Ukryty"));
                await WithdrawAsync(_operator, withdrawn);
                break;
            case "deleted":
                (hidden, _) = await PublishAsync(_operator, "ukryty", Deletable("Ukryty"));
                await DeleteContentAsync(_operator, hidden);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario));
        }

        return (hidden, visible);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task An_invisible_content_does_not_leak_through_lists_details_offline_or_batch(string scenario)
    {
        var (hidden, visible) = await ArrangeAsync(scenario);
        using var reader = fixture.Reader(language: ReaderLanguage(scenario));

        foreach (var url in new[] { Routes.Catalog.Contents, $"{Routes.Catalog.Contents}?sort=title", $"{Routes.Catalog.Contents}?tag=sen", $"{Routes.Catalog.Contents}?type=article&limit=50" })
            (await reader.ReadOkAsync(url)).Items().Ids().Should().Equal([visible], url);

        await (await reader.GetAsync($"{Routes.Catalog.Contents}/ukryty", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await reader.GetAsync($"{Routes.Catalog.Contents}/ukryty/offline", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await reader.ReadOkAsync($"{Routes.Catalog.Contents}/widoczny")).GetProperty("summary").GetProperty("id").GetGuid().Should().Be(visible);

        var batch = await reader.BatchOkAsync(new { ids = new[] { hidden, visible }, slugs = new[] { "ukryty", "widoczny" } });
        batch.EnumerateArray().Ids().Should().Equal(visible);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task An_invisible_content_does_not_leak_through_references(string scenario)
    {
        var (_, visible) = await ArrangeAsync(scenario);
        using var reader = fixture.Reader(language: ReaderLanguage(scenario));

        (await reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}")).Items().Ids().Should().Equal(visible);
        (await reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}&role=checks")).Items().Ids().Should().Equal(visible);
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task An_invisible_content_does_not_leak_through_sync(string scenario)
    {
        using var reader = fixture.Reader(language: ReaderLanguage(scenario));
        var since = (await reader.ReadOkAsync(Routes.Catalog.Sync)).GetProperty("next").GetString();
        var (hidden, visible) = await ArrangeAsync(scenario);

        var full = await reader.ReadOkAsync(Routes.Catalog.Sync);
        full.GetProperty("changed").EnumerateArray().Ids().Should().Equal(visible);
        full.GetProperty("removed").GetArrayLength().Should().Be(0);

        var delta = await reader.ReadOkAsync($"{Routes.Catalog.Sync}?since={since}");
        delta.GetProperty("changed").EnumerateArray().Ids().Should().Equal(visible);
        var removed = delta.GetProperty("removed").EnumerateArray().Select(e => e.GetGuid()).ToList();
        if (scenario is "withdrawn" or "deleted")
        {
            // Materiał był widoczny po `since` i przestał: musi trafić do removed (klient mógł go mieć).
            removed.Should().Equal(hidden);
        }
        else
        {
            removed.Should().BeEmpty("materiał nigdy nie był widoczny dla tego czytelnika");
        }
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task An_invisible_content_is_omitted_from_course_lessons(string scenario)
    {
        var (hidden, visible) = await ArrangeAsync(scenario);
        var language = ReaderLanguage(scenario);
        var courseId = await CreateCourseAsync(_operator, "kurs");
        await InsertCourseVersionAsync(fixture, courseId, language, 1, VersionState.Published, hidden, visible);
        using var reader = fixture.Reader(language: language);

        var course = await reader.ReadOkAsync($"{Routes.Catalog.Courses}/kurs");
        var lessons = course.GetProperty("modules").EnumerateArray().SelectMany(m => m.GetProperty("lessons").EnumerateArray()).ToList();
        lessons.Select(l => l.GetProperty("content").GetProperty("id").GetGuid()).Should().Equal(visible);
        course.GetProperty("summary").GetProperty("lessonCount").GetInt32().Should().Be(1);

        var listed = (await reader.ReadOkAsync(Routes.Catalog.Courses)).Items().Single();
        listed.GetProperty("lessonCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Removed_does_not_report_a_withdrawn_content_of_another_experience_or_language()
    {
        using var reader = fixture.Reader();
        var since = (await reader.ReadOkAsync(Routes.Catalog.Sync)).GetProperty("next").GetString();

        var (_, fizjo) = await PublishAsync(_operator, "fizjo", Publishable("Fizjo", "Treść.", "fizjo"));
        var english = await CreateContentAsync(_operator, "angielski");
        var englishVersion = await PublishVersionAsync(_operator, english, Publishable("English"), "en");
        await WithdrawAsync(_operator, fizjo);
        await WithdrawAsync(_operator, englishVersion);
        var (deletedFizjo, _) = await PublishAsync(_operator, "fizjo-usuniety", Publishable("Fizjo", "Treść.", "fizjo"));
        await DeleteContentAsync(_operator, deletedFizjo);

        var delta = await reader.ReadOkAsync($"{Routes.Catalog.Sync}?since={since}");
        delta.GetProperty("changed").GetArrayLength().Should().Be(0);
        delta.GetProperty("removed").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task A_panel_token_without_experience_cannot_read_and_a_reader_token_cannot_use_the_panel()
    {
        await PublishAsync(_operator, "widoczny", Publishable("Widoczny"));
        using var panel = fixture.CreateClient(new TestIdentity(TestIdentity.Admin("operator").Claims, "pl"));

        foreach (var url in new[] { Routes.Catalog.Contents, $"{Routes.Catalog.Contents}/widoczny", $"{Routes.Catalog.Contents}/widoczny/offline", Routes.Catalog.Courses, $"{Routes.Catalog.Courses}/kurs", Routes.Catalog.Sync, $"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}" })
            await (await panel.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await panel.PostAsJsonAsync(Routes.Catalog.ContentsBatch, new { slugs = new[] { "widoczny" } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");

        using var anonymous = fixture.CreateAnonymousClient();
        (await anonymous.GetAsync(Routes.Catalog.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var reader = fixture.Reader();
        await (await reader.GetAsync($"{Routes.Editorial.WhereUsed}?kind=quiz&code={SampleIds.SenQuiz1}", Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }
}
