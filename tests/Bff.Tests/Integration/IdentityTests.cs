using System.Net;
using System.Security.Claims;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Activity;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Activity.ActivityApi;
using Materials.Tests.Integration.Catalog;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// Tożsamość: BFF waliduje token sam (własny odbiorca), przekazuje go serwisowi bez zmian, a użytkownika wyznacza serwis
/// z <c>sub</c> — dwóch użytkowników nie widzi przez BFF swoich ulubionych ani historii.
/// </summary>
[Collection("bff")]
public class IdentityTests(BffAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static readonly System.Text.Json.JsonSerializerOptions EventJson = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private static async Task PostEventsAsync(HttpClient client, params Ev[] events)
    {
        var response = await client.PostAsync(BffRoutes.Events, System.Net.Http.Json.JsonContent.Create(new { events }, options: EventJson), Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Sub_of_the_forwarded_token_decides_whose_favourites_and_history_are_read()
    {
        var sen = await SeedContentAsync(fixture.Service, "sen");
        var ruch = await SeedContentAsync(fixture.Service, "ruch");
        using var anna = fixture.MentalClient(TestIdentity.Reader("anna", "mental", "pl"));
        using var jan = fixture.MentalClient(TestIdentity.Reader("jan", "mental", "pl"));

        await PostEventsAsync(anna, Favorite(sen, T0), Progress(sen, T0, percent: 10, position: 5));
        await PostEventsAsync(jan, Favorite(ruch, T0));

        (await anna.ReadOkAsync(BffRoutes.Favorites)).Items().Select(i => i.GetProperty("content").GetProperty("id").GetGuid()).Should().Equal(sen.ContentId);
        (await jan.ReadOkAsync(BffRoutes.Favorites)).Items().Select(i => i.GetProperty("content").GetProperty("id").GetGuid()).Should().Equal(ruch.ContentId);
        (await anna.ReadOkAsync(BffRoutes.History)).Items().Select(i => i.GetProperty("content").GetProperty("id").GetGuid()).Should().Contain(sen.ContentId);
        (await jan.ReadOkAsync(BffRoutes.History)).Items().Select(i => i.GetProperty("content").GetProperty("id").GetGuid()).Should().NotContain(sen.ContentId);
    }

    [Fact]
    public async Task The_authorization_header_reaches_the_service_unchanged()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "{\"items\":[]}");
        await using var host = fixture.MentalWith(() => stub);
        var token = BffTokens.For(TestIdentity.Reader("anna", "mental", "pl"));
        using var client = BffAppFixture.CreateClient(host, token);

        (await client.GetAsync(BffRoutes.Favorites, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        stub.Requests.Single().Authorization.Should().Be($"Bearer {token}");
    }

    [Fact]
    public async Task A_token_for_another_audience_is_401_from_the_bff_without_calling_the_service()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "{\"items\":[]}");
        await using var host = fixture.MentalWith(() => stub);
        var reader = TestIdentity.Reader("anna", "mental", "pl");

        foreach (var audiences in new[] { new[] { TestIdentity.Audience }, [BffTokens.FizjoAudience, TestIdentity.Audience] })
        {
            using var client = BffAppFixture.CreateClient(host, BffTokens.For(reader, audiences));
            await (await client.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        }

        stub.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Each_bff_accepts_only_its_own_audience()
    {
        var reader = TestIdentity.Reader("anna", "mental", "pl");
        using var mentalOnly = BffAppFixture.CreateClient(fixture.Fizjo, BffTokens.For(reader, BffTokens.MentalAudience, TestIdentity.Audience));
        using var fizjoOnly = BffAppFixture.CreateClient(fixture.Mental, BffTokens.For(reader, BffTokens.FizjoAudience, TestIdentity.Audience));

        await (await mentalOnly.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await (await fizjoOnly.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task No_token_or_a_token_signed_with_another_key_is_401()
    {
        using var anonymous = BffAppFixture.CreateClient(fixture.Mental, token: null);
        await (await anonymous.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");

        var forged = BffTokens.For(TestIdentity.Reader("anna", "mental", "pl"))[..^4] + "AAAA";
        using var forger = BffAppFixture.CreateClient(fixture.Mental, forged);
        await (await forger.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task The_service_decides_scopes_and_its_403_passes_through()
    {
        // Token ważny dla BFF-a, ale bez zakresów czytelnika (np. konto panelu): BFF go przepuszcza, serwis odmawia.
        using var panel = fixture.MentalClient(TestIdentity.Admin("operator"));
        using var noScopes = BffAppFixture.CreateClient(fixture.Mental, BffTokens.Create([new Claim("sub", "anna")], BffTokens.AllAudiences));

        await (await panel.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await panel.GetAsync(BffRoutes.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await noScopes.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task A_token_valid_for_the_bff_but_not_for_the_service_gets_the_service_401()
    {
        using var bffOnly = BffAppFixture.CreateClient(fixture.Mental, BffTokens.For(TestIdentity.Reader("anna", "mental", "pl"), BffTokens.MentalAudience));

        await (await bffOnly.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }
}
