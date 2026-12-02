using Materials.Application.Features.Library.Ports;
using Materials.Domain.Common;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Tests.Markup;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Library.ActivityApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// Port <see cref="ICatalogFacts"/> zaimplementowany przez host nad modelem odczytu. Logi poleceń pomijają tabele biblioteki
/// użytkownika: liczą tylko odczyty danych materiałów i kursów.
/// </summary>
[Collection("app")]
public class CatalogFactsTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<T> Facts<T>(Func<ICatalogFacts, Task<T>> query)
    {
        await using var scope = fixture.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ICatalogFacts>());
    }

    [Fact]
    public async Task Version_facts_come_from_the_published_version_including_checklists_and_required_quizzes()
    {
        const string body = """
            Wstęp.

            :::checklist{#l1 title="Przed snem"}
            - [ ] Wywietrz sypialnię {#i1}
            - [ ] Odłóż telefon {#i2}
            :::

            :::checklist{#l2}
            - [ ] Zgaś światło {#i3}
            :::

            :::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
            :::
            """;
        var command = Publishable("Sen", body, "mental", "fizjo") with
        {
            CompletionPercent = 80, CompletionMinSec = 120, RequiredQuizCodes = [SampleIds.SenQuiz1],
        };
        var (contentId, versionId) = await PublishAsync(_operator, "sen", command);

        var facts = await Facts(f => f.GetVersionAsync(versionId, Ct));

        facts.Should().NotBeNull();
        facts!.ContentId.Should().Be(contentId);
        facts.VersionId.Should().Be(versionId);
        facts.Language.Should().Be(Lang("pl"));
        facts.CompletionPercent.Should().Be(80);
        facts.CompletionMinSec.Should().Be(120);
        facts.RequiredQuizIds.Should().Equal(SampleIds.SenQuiz1Guid);
        (await Facts(f => f.GetChecklistItemsAsync(versionId, Ct)))
            .Should().Equal(new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2"), new ChecklistItemRef("l2", "i3"));
        facts.Experiences.Should().BeEquivalentTo([Exp("mental"), Exp("fizjo")]);
    }

    [Fact]
    public async Task Only_versions_that_are_or_were_published_of_non_deleted_contents_have_facts()
    {
        var published = await SeedContentAsync(fixture, "a");
        var superseded = await SeedContentAsync(fixture, "b", state: VersionState.Withdrawn);
        var draft = await SeedContentAsync(fixture, "c", state: VersionState.Draft, everPublished: false);
        var approved = await SeedContentAsync(fixture, "d", state: VersionState.Approved, everPublished: false);
        var deleted = await SeedContentAsync(fixture, "e", deleted: true);

        (await Facts(f => f.GetVersionAsync(published.VersionId, Ct))).Should().NotBeNull();
        (await Facts(f => f.GetVersionAsync(superseded.VersionId, Ct))).Should().NotBeNull();
        (await Facts(f => f.GetVersionAsync(draft.VersionId, Ct))).Should().BeNull();
        (await Facts(f => f.GetVersionAsync(approved.VersionId, Ct))).Should().BeNull();
        (await Facts(f => f.GetVersionAsync(deleted.VersionId, Ct))).Should().BeNull();
        (await Facts(f => f.GetVersionAsync(Guid.NewGuid(), Ct))).Should().BeNull();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"blocks":{"type":"checklist"}}""")]
    [InlineData("""{"blocks":[{"type":"checklist","id":5,"items":[{"id":"i1"}]},{"type":"checklist","id":"l9","items":"x"}]}""")]
    public async Task Malformed_body_json_gives_an_empty_checklist_list(string body)
    {
        var content = await SeedContentAsync(fixture, "zly", body: body);

        var items = await Facts(f => f.GetChecklistItemsAsync(content.VersionId, Ct));

        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Facts_of_many_versions_come_in_one_query_and_unavailable_versions_are_left_out()
    {
        var published = await SeedContentAsync(fixture, "a");
        var superseded = await SeedContentAsync(fixture, "b", state: VersionState.Withdrawn);
        var draft = await SeedContentAsync(fixture, "c", state: VersionState.Draft, everPublished: false);
        var deleted = await SeedContentAsync(fixture, "d", deleted: true);
        var log = new CommandLog(sql => !LibraryTables.Touches(sql));
        await using var host = fixture.WithDbInterceptor(log);
        await using var scope = host.Services.CreateAsyncScope();

        var facts = await scope.ServiceProvider.GetRequiredService<ICatalogFacts>().GetVersionsAsync(
            [published.VersionId, superseded.VersionId, draft.VersionId, deleted.VersionId, Guid.NewGuid()], Ct);

        facts.Keys.Should().BeEquivalentTo([published.VersionId, superseded.VersionId]);
        facts[published.VersionId].ContentId.Should().Be(published.ContentId);
        log.Commands.Should().ContainSingle();
        (await Facts(f => f.GetVersionsAsync([], Ct))).Should().BeEmpty();
    }

    [Fact]
    public async Task Content_facts_list_experiences_of_versions_that_are_or_were_published()
    {
        var content = await SeedContentAsync(fixture, "a", experience: "mental");
        await AddVersionAsync(fixture, content.ContentId, "en", experience: "fizjo");
        var draft = await SeedContentAsync(fixture, "b", state: VersionState.Draft, everPublished: false);
        var deleted = await SeedContentAsync(fixture, "c", deleted: true);

        (await Facts(f => f.GetContentAsync(content.ContentId, Ct)))!.Experiences.Should().BeEquivalentTo([Exp("mental"), Exp("fizjo")]);
        (await Facts(f => f.GetContentAsync(draft.ContentId, Ct))).Should().BeNull();
        (await Facts(f => f.GetContentAsync(deleted.ContentId, Ct))).Should().BeNull();
        (await Facts(f => f.GetContentAsync(Guid.NewGuid(), Ct))).Should().BeNull();
    }

    [Fact]
    public async Task Course_facts_list_lessons_in_order_one_by_one_and_in_a_batch()
    {
        var first = await PublishedContentAsync(_operator, "lekcja-1");
        var second = await PublishedContentAsync(_operator, "lekcja-2");
        var (courseId, courseVersionId, rowVersion) = await CreateCourseDraftAsync(_operator);
        await SaveCourseOkAsync(_operator, courseVersionId, rowVersion,
            Catalog.CourseApi.Publishable(Module("M1", second), Module("M2", first)));
        await CourseThroughAsync(_operator, courseVersionId);

        var course = await Facts(f => f.GetCourseVersionAsync(courseVersionId, Ct));

        course.Should().NotBeNull();
        (course!.CourseId, course.CourseVersionId, course.Language).Should().Be((courseId, courseVersionId, Lang("pl")));
        course.Lessons.Select(l => l.ContentId).Should().Equal(second, first);
        course.Lessons.Select(l => l.LessonId).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
        course.Experiences.Should().Equal(Exp("mental"));
        (await Facts(f => f.GetCourseVersionAsync(Guid.NewGuid(), Ct))).Should().BeNull();

        await CourseTransitionOkAsync(_operator, courseVersionId, "withdrawn");

        (await Facts(f => f.GetCourseVersionAsync(courseVersionId, Ct))).Should().NotBeNull("wersja była opublikowana");
        var many = await Facts(f => f.GetCourseVersionsAsync([courseVersionId, Guid.NewGuid()], Ct));
        many.Keys.Should().Equal(courseVersionId);
        many[courseVersionId].Lessons.Select(l => l.ContentId).Should().Equal(second, first);
    }

    [Fact]
    public async Task A_batch_of_progress_events_reads_version_facts_once_without_the_body()
    {
        var content = await SeedContentAsync(fixture, "sen");
        var log = new CommandLog(sql => !LibraryTables.Touches(sql));
        await using var host = fixture.WithDbInterceptor(log);
        using var user = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), host);
        var events = Enumerable.Range(0, 50).Select(i => Progress(content, T0.AddSeconds(i), percent: i, delta: 1)).ToArray();

        (await user.PostAsync(events)).Should().HaveCount(50).And.OnlyContain(r => r.Status == "applied");

        // Dwa polecenia: sprawdzenie parametru experience ze słownikiem (R4b, przed handlerem) i jedno zapytanie o fakty wersji na partię.
        log.Commands.Should().HaveCount(2);
        log.Commands.Should().ContainSingle(sql => sql.Contains("[exper_experience]", StringComparison.Ordinal), "jedno sprawdzenie experience");
        log.Commands.Where(sql => !sql.Contains("[exper_experience]", StringComparison.Ordinal))
            .Should().ContainSingle("jedno zapytanie o fakty wersji na partię");
        log.Commands.Should().NotContain(sql => sql.Contains("covex_body_json", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Checklist_items_are_read_only_for_checklist_events_and_once_per_version()
    {
        var content = await SeedContentAsync(fixture, "sen");
        var log = new CommandLog(sql => !LibraryTables.Touches(sql));
        await using var host = fixture.WithDbInterceptor(log);
        using var user = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"), host);

        (await user.PostAsync(Check(content, T0, "l1", "i1", true), Check(content, T0.AddSeconds(1), "l1", "i2", true)))
            .Should().OnlyContain(r => r.Status == "applied");

        log.Commands.Where(sql => sql.Contains("covex_body_json", StringComparison.Ordinal)).Should().ContainSingle();
    }
}
