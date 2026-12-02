using Materials.Domain.Codes;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Materials.IntegrationTests.Library.ActivityApi;

namespace Materials.IntegrationTests.Library;

/// <summary>
/// <c>favorite_removed</c> usuwa wiersz użytkownika bez pytania Katalogu: działa także po usunięciu materiału albo
/// po wyjściu materiału z experience; brak wiersza to też <c>applied</c>.
/// </summary>
[Collection("app")]
public class FavoriteRemovalTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _user = fixture.User("user-1");

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _user.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_favorite_can_be_removed_after_the_content_was_deleted()
    {
        var content = await SeedContentAsync(fixture, "sen");
        await _user.PostAsync(Favorite(content, T0));
        await fixture.WithTestDbAsync(db => db.Contents.IgnoreQueryFilters().Where(c => c.Id == content.ContentId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), Ct));

        var removal = Favorite(content, T0.AddMinutes(1), added: false);

        (await _user.PostAsync(removal)).Should().Equal(EventResult.Applied(removal.ClientEventId!.Value));
        (await fixture.WithTestDbAsync(db => db.Favorites.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task A_favorite_can_be_removed_after_the_content_left_the_experience()
    {
        var content = await SeedContentAsync(fixture, "sen");
        await _user.PostAsync(Favorite(content, T0));
        await fixture.WithTestDbAsync(db => db.ContentVersionExperiences.Where(e => e.VersionId == content.VersionId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ExperienceCode, Exp("fizjo")), Ct));

        var removal = Favorite(content, T0.AddMinutes(1), added: false);

        (await _user.PostAsync(removal)).Should().Equal(EventResult.Applied(removal.ClientEventId!.Value));
        (await fixture.WithTestDbAsync(db => db.Favorites.CountAsync(Ct))).Should().Be(0);
    }

    [Fact]
    public async Task Removing_a_favorite_that_does_not_exist_is_applied_recorded_and_emits_nothing()
    {
        var ghost = new SeededContent(Guid.NewGuid(), Guid.NewGuid(), "pl");
        var removal = Favorite(ghost, T0, added: false);

        (await _user.PostAsync(removal)).Should().Equal(EventResult.Applied(removal.ClientEventId!.Value));
        (await _user.PostAsync(removal)).Should().Equal(EventResult.Duplicate(removal.ClientEventId!.Value));
        (await fixture.WithTestDbAsync(db => db.ProcessedClientEvents.CountAsync(Ct))).Should().Be(1);
        (await OutboxCountAsync(fixture)).Should().Be(0);
    }

    [Fact]
    public async Task Removal_without_ContentId_is_invalid()
    {
        var removal = new Ev(Guid.NewGuid(), "favorite_removed", T0);

        (await _user.PostAsync(removal)).Should().Equal(EventResult.Ignored(removal.ClientEventId!.Value, "invalid_value"));
    }

    [Fact]
    public async Task Another_users_favorite_is_not_removed()
    {
        var content = await SeedContentAsync(fixture, "sen");
        using var other = fixture.User("user-2");
        await other.PostAsync(Favorite(content, T0));

        await _user.PostAsync(Favorite(content, T0.AddMinutes(1), added: false));

        (await fixture.WithTestDbAsync(db => db.Favorites.SingleAsync(Ct))).UserId.Should().Be("user-2");
    }
}
