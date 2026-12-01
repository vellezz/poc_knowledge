using System.Net;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.Tests.Integration.Activity.ActivityApi;
using static Materials.Tests.Integration.Activity.LibraryApi;

namespace Materials.Tests.Integration.Activity;

/// <summary>
/// Review Focus 4: ulubione, historia, „kontynuuj” i stan pomijają materiały niewidoczne dla (experience, język)
/// żądania — wycofane, z innym experience, bez wersji w języku, usunięte — a wiersze Aktywności zostają w bazie.
/// Po ponownej publikacji materiał wraca na listy.
/// </summary>
[Collection("app")]
public class MyLibraryVisibilityTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _events = fixture.User("user-1");
    private SeededContent _visible = null!;
    private SeededContent _hidden = null!;

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        _visible = await SeedRuleAsync(fixture, "widoczny", percent: 90, minSec: null);
        _hidden = await SeedRuleAsync(fixture, "znikajacy", percent: 90, minSec: null);
        await _events.PostAsync(
            Favorite(_visible, T0), Opened(_visible, T0), Favorite(_hidden, T0.AddMinutes(1)), Progress(_hidden, T0.AddMinutes(1), percent: 30));
    }

    public ValueTask DisposeAsync()
    {
        _events.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task ShouldBeHiddenAsync(HttpClient me)
    {
        (await me.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().NotContain(_hidden.ContentId);
        (await me.GetOkAsync(Routes.Me.History)).ContentIds().Should().NotContain(_hidden.ContentId);
        (await me.GetOkAsync($"{Routes.Me.History}?status=started")).ContentIds().Should().NotContain(_hidden.ContentId);
        (await me.GetOkAsync(Routes.Me.Continue)).ContentIds().Should().NotContain(_hidden.ContentId);
        await (await me.GetAsync($"{Routes.Me.Contents}/{_hidden.ContentId}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await fixture.WithActivityAsync(db => db.Favorites.CountAsync(f => f.ContentId == _hidden.ContentId, Ct))).Should().Be(1, "wiersz zostaje");
        (await fixture.WithActivityAsync(db => db.UserContentStates.CountAsync(s => s.ContentId == _hidden.ContentId, Ct))).Should().Be(1, "wiersz zostaje");
    }

    private async Task ShouldBeListedAsync(HttpClient me)
    {
        (await me.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().Equal(_hidden.ContentId, _visible.ContentId);
        (await me.GetOkAsync(Routes.Me.History)).ContentIds().Should().Equal(_hidden.ContentId, _visible.ContentId);
        (await me.GetOkAsync(Routes.Me.Continue)).ContentIds().Should().Equal(_hidden.ContentId, _visible.ContentId);
        (await me.GetOkAsync($"{Routes.Me.Contents}/{_hidden.ContentId}/state")).GetProperty("progressPercent").GetInt32().Should().Be(30);
    }

    [Fact]
    public async Task A_withdrawn_content_is_hidden_and_returns_after_republication()
    {
        using var me = fixture.Me("user-1");
        await ShouldBeListedAsync(me);

        await SetContentStateAsync(fixture, _hidden.VersionId, VersionState.Withdrawn);
        await ShouldBeHiddenAsync(me);
        (await me.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().Equal(_visible.ContentId);

        await AddLanguageAsync(fixture, _hidden.ContentId, "pl", versionNo: 2);
        await ShouldBeListedAsync(me);
    }

    [Fact]
    public async Task A_content_whose_published_version_left_the_experience_is_hidden_and_returns_when_republished_for_it()
    {
        using var me = fixture.Me("user-1");
        await SetContentStateAsync(fixture, _hidden.VersionId, VersionState.Withdrawn);
        var fizjo = await AddLanguageAsync(fixture, _hidden.ContentId, "pl", experience: "fizjo", versionNo: 2);

        await ShouldBeHiddenAsync(me);
        using var fizjoReader = fixture.Me("user-1", experience: "fizjo");
        (await fizjoReader.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().ContainSingle().Which.Should().Be(_hidden.ContentId, "w fizjo jest widoczny");

        await SetContentStateAsync(fixture, fizjo.VersionId, VersionState.Withdrawn);
        await AddLanguageAsync(fixture, _hidden.ContentId, "pl", experience: "mental", versionNo: 3);
        await ShouldBeListedAsync(me);
    }

    [Fact]
    public async Task A_content_without_a_version_in_the_request_language_is_hidden_until_it_gets_one()
    {
        using var en = fixture.Me("user-1", language: "en");
        await AddLanguageAsync(fixture, _visible.ContentId, "en");

        (await en.GetOkAsync(Routes.Me.Favorites)).ContentIds().Should().Equal(_visible.ContentId);
        await ShouldBeHiddenAsync(en);

        await AddLanguageAsync(fixture, _hidden.ContentId, "en");
        await ShouldBeListedAsync(en);
        (await en.GetOkAsync(Routes.Me.Favorites)).GetProperty("items")[0].GetProperty("content").GetProperty("language").GetString().Should().Be("en");
    }

    [Fact]
    public async Task A_deleted_content_is_hidden_and_its_rows_stay()
    {
        using var me = fixture.Me("user-1");

        await SetDeletedAsync(fixture, _hidden.ContentId);

        await ShouldBeHiddenAsync(me);
        (await me.GetOkAsync(Routes.Me.History)).ContentIds().Should().Equal(_visible.ContentId);
    }

    [Fact]
    public async Task A_draft_only_content_never_shows_up()
    {
        var draft = await fixture.WithCatalogAsync(async db =>
        {
            var content = new Content { Id = Guid.CreateVersion7(), Slug = "szkic", Type = ContentType.Article, CreatedAt = T0, UpdatedAt = T0 };
            content.Versions.Add(NewVersion("pl", VersionState.Draft, false, null, "mental", []));
            db.Contents.Add(content);
            await db.SaveChangesAsync(Ct);
            return content.Id;
        });
        using var me = fixture.Me("user-1");

        await (await me.GetAsync($"{Routes.Me.Contents}/{draft}/state", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }
}
