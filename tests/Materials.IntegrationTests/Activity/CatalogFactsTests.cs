using Materials.Activity.Ports;
using Materials.Catalog.Entities;
using Materials.IntegrationTests.Infrastructure;
using Materials.Markup.Tests;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Activity.ActivityApi;
using static Materials.IntegrationTests.Catalog.CourseApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Activity;

/// <summary>Port <see cref="ICatalogFacts"/> zaimplementowany przez host nad danymi Katalogu.</summary>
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
        facts.Language.Should().Be("pl");
        facts.CompletionPercent.Should().Be(80);
        facts.CompletionMinSec.Should().Be(120);
        facts.RequiredQuizIds.Should().Equal(SampleIds.SenQuiz1Guid);
        facts.ChecklistItems.Should().Equal(new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2"), new ChecklistItemRef("l2", "i3"));
        facts.Experiences.Should().BeEquivalentTo("mental", "fizjo");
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

        var facts = await Facts(f => f.GetVersionAsync(content.VersionId, Ct));

        facts!.ChecklistItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Content_facts_list_experiences_of_versions_that_are_or_were_published()
    {
        var content = await SeedContentAsync(fixture, "a", experience: "mental");
        await AddVersionAsync(fixture, content.ContentId, "en", experience: "fizjo");
        var draft = await SeedContentAsync(fixture, "b", state: VersionState.Draft, everPublished: false);
        var deleted = await SeedContentAsync(fixture, "c", deleted: true);

        (await Facts(f => f.GetContentAsync(content.ContentId, Ct)))!.Experiences.Should().BeEquivalentTo("mental", "fizjo");
        (await Facts(f => f.GetContentAsync(draft.ContentId, Ct))).Should().BeNull();
        (await Facts(f => f.GetContentAsync(deleted.ContentId, Ct))).Should().BeNull();
        (await Facts(f => f.GetContentAsync(Guid.NewGuid(), Ct))).Should().BeNull();
    }

    [Fact]
    public async Task Course_facts_list_lessons_in_order_and_published_courses_containing_a_content_are_found()
    {
        var first = await PublishedContentAsync(_operator, "lekcja-1");
        var second = await PublishedContentAsync(_operator, "lekcja-2");
        var (courseId, courseVersionId, rowVersion) = await CreateCourseDraftAsync(_operator);
        await SaveCourseOkAsync(_operator, courseVersionId, rowVersion,
            Catalog.CourseApi.Publishable(Module("M1", second), Module("M2", first)));
        await CourseThroughAsync(_operator, courseVersionId);

        var course = await Facts(f => f.GetCourseVersionAsync(courseVersionId, Ct));

        course.Should().NotBeNull();
        (course!.CourseId, course.CourseVersionId, course.Language).Should().Be((courseId, courseVersionId, "pl"));
        course.Lessons.Select(l => l.ContentId).Should().Equal(second, first);
        course.Lessons.Select(l => l.LessonId).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
        course.Experiences.Should().Equal("mental");
        (await Facts(f => f.GetPublishedCourseIdsContainingAsync(first, Ct))).Should().Equal(courseId);
        (await Facts(f => f.GetCourseVersionAsync(Guid.NewGuid(), Ct))).Should().BeNull();

        await CourseTransitionOkAsync(_operator, courseVersionId, "withdrawn");

        (await Facts(f => f.GetPublishedCourseIdsContainingAsync(first, Ct))).Should().BeEmpty();
        (await Facts(f => f.GetCourseVersionAsync(courseVersionId, Ct))).Should().NotBeNull("wersja była opublikowana");
    }
}
