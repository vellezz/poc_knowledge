using System.Net;
using Materials.Domain.Common;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class DiscardVersionTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _author = fixture.CreateClient(TestIdentity.Admin("author", "autor-7"));
    private readonly HttpClient _reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer", "recenzent-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _author.Dispose();
        _reviewer.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_discarded_draft_is_gone_and_the_language_takes_a_new_version()
    {
        var (contentId, published, row) = await CreateDraftAsync(_author);
        await SaveOkAsync(_author, published, row, Command("Akapit.") with { Experiences = ["mental"] });
        await SetStateAsync(fixture, published, VersionState.Published);
        var (draft, draftRow) = await CreateVersionAsync(_author, contentId, "pl", published);
        await SaveOkAsync(_author, draft, draftRow, Command("""
            :::checklist{#l1}
            - [ ] Raz {#i1}
            :::
            """) with { Experiences = ["mental"], CompletionPercent = 80 });

        (await _author.DeleteAsync($"{Routes.Editorial.Versions}/{draft}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await _author.GetAsync($"{Routes.Editorial.Versions}/{draft}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var left = await fixture.WithTestDbAsync(db => db.ContentVersions.Select(v => v.State).ToListAsync(Ct));
        left.Should().Equal(VersionState.Published);
        await CreateVersionAsync(_author, contentId, "pl", published);
    }

    [Theory]
    [InlineData(VersionState.InReview)]
    [InlineData(VersionState.Approved)]
    [InlineData(VersionState.Published)]
    [InlineData(VersionState.Withdrawn)]
    public async Task Only_a_draft_can_be_discarded(VersionState state)
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);
        await SetStateAsync(fixture, versionId, state);

        await (await _author.DeleteAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_not_editable");
    }

    [Fact]
    public async Task A_draft_a_translation_came_from_stays()
    {
        var (contentId, versionId, _) = await CreateDraftAsync(_author);
        await CreateVersionAsync(_author, contentId, "en", versionId);

        await (await _author.DeleteAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "version_has_translation");
    }

    [Fact]
    public async Task Discarding_requires_the_write_scope()
    {
        var (_, versionId, _) = await CreateDraftAsync(_author);

        (await _reviewer.DeleteAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_draft_of_a_course_is_discarded_with_its_modules()
    {
        var lesson = await CreateContentAsync(_author, "lekcja");
        var (_, versionId, row) = await CreateCourseDraftAsync(_author);
        await SaveCourseOkAsync(_author, versionId, row, CourseCommand("Kurs", Module("Moduł", lesson)));

        (await _author.DeleteAsync($"{Routes.Editorial.CourseVersions}/{versionId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await fixture.WithTestDbAsync(db => db.CourseVersions.CountAsync(Ct))).Should().Be(0);
    }
}
