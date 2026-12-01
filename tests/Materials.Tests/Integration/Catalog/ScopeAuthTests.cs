using System.Net;
using System.Net.Http.Json;
using Materials.Shared.Auth;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

/// <summary>
/// Zestawy zakresów, których dawne role nie dawały: każde uprawnienie działa osobno, endpointy redakcji wymagają
/// <c>materials.content.read</c>, porównanie zakresu jest dokładne.
/// </summary>
[Collection("app")]
public class ScopeAuthTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> TransitionAsync(HttpClient client, Guid versionId, string to)
        => client.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/transitions", new { to }, Ct);

    [Fact]
    public async Task Publish_without_write_publishes_but_cannot_save_or_submit()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_operator);
        using var publisher = fixture.CreateClient(TestIdentity.Scoped("wydawca-1", Scopes.ContentRead, Scopes.ContentPublish));
        var command = Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 };

        await (await SaveAsync(publisher, versionId, rowVersion, command)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await SaveOkAsync(_operator, versionId, rowVersion, command);
        await (await TransitionAsync(publisher, versionId, "in_review")).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");

        (await TransitionAsync(_operator, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await TransitionAsync(_operator, versionId, "approved")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await TransitionAsync(publisher, versionId, "published")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await TransitionAsync(publisher, versionId, "withdrawn")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Review_without_write_approves_but_cannot_create()
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_operator);
        await SaveOkAsync(_operator, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
        (await TransitionAsync(_operator, versionId, "in_review")).StatusCode.Should().Be(HttpStatusCode.OK);
        using var reviewer = fixture.CreateClient(TestIdentity.Scoped("recenzent-2", Scopes.ContentRead, Scopes.ContentReview));

        await (await reviewer.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "nowy", type = "article" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        (await TransitionAsync(reviewer, versionId, "approved")).StatusCode.Should().Be(HttpStatusCode.OK);
        await (await TransitionAsync(reviewer, versionId, "published")).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Delete_without_write_deletes_but_cannot_create()
    {
        var contentId = await CreateContentAsync(_operator, "do-usuniecia");
        using var deleter = fixture.CreateClient(TestIdentity.Scoped("usuwajacy-1", Scopes.ContentRead, Scopes.ContentDelete));

        await (await deleter.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "nowy", type = "article" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        (await deleter.DeleteAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Reindex_needs_the_search_reindex_scope_and_delete_is_not_enough()
    {
        using var deleter = fixture.CreateClient(TestIdentity.Scoped("usuwajacy-1", Scopes.ContentRead, Scopes.ContentDelete));
        using var reindexer = fixture.CreateClient(TestIdentity.Scoped("operacje-1", Scopes.ContentRead, Scopes.SearchReindex));

        await (await deleter.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        (await reindexer.PostAsync($"{Routes.Editorial.Reindex}?language=pl", null, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Dictionaries_write_alone_changes_dictionaries_but_not_contents()
    {
        using var lexicographer = fixture.CreateClient(TestIdentity.Scoped("slownik-1", Scopes.ContentRead, Scopes.DictionariesWrite));

        (await lexicographer.PutAsJsonAsync($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" }, Ct)).IsSuccessStatusCode.Should().BeTrue();
        await (await lexicographer.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "nowy", type = "article" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Every_editorial_endpoint_also_requires_content_read()
    {
        using var writerOnly = fixture.CreateClient(TestIdentity.Scoped("autor-9", Scopes.ContentWrite, Scopes.ContentPublish, Scopes.DictionariesWrite));

        await (await writerOnly.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await writerOnly.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "nowy", type = "article" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await writerOnly.PutAsJsonAsync($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData("MATERIALS.CONTENT.READ")]
    [InlineData("materials.content")]
    [InlineData("materials.content.read.all")]
    public async Task A_scope_matches_only_exactly(string scope)
    {
        using var client = fixture.CreateClient(TestIdentity.Scoped("u-1", scope));

        await (await client.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Reader_scopes_do_not_open_the_panel_and_editorial_scopes_do_not_open_the_reader_api()
    {
        using var reader = fixture.CreateClient(TestIdentity.Scoped("czytelnik-1", Scopes.CatalogRead, Scopes.Activity));
        using var editor = fixture.CreateClient(TestIdentity.Scoped("panel-1", TestIdentity.RoleScopes("operator")));

        await (await reader.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await editor.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await editor.GetAsync(Routes.Me.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }
}
