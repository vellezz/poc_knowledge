using System.Net;
using System.Security.Claims;
using System.Web;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;

namespace Bff.Tests.Integration;

/// <summary>
/// Budowa żądania do serwisu (fix round 1): ścieżka i zapytanie klienta nie mogą wyjść poza docelowy zasób ani dopisać
/// parametru (M3); równoległe żądania dwóch użytkowników niosą każde swój token (M7); udokumentowane zachowanie
/// <c>limit=abc</c> przy tokenie bez zakresu (M7, por. M4).
/// </summary>
[Collection("bff")]
public class RequestForwardingTests(BffAppFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    private static StubDownstream Ok() => StubDownstream.Json(HttpStatusCode.OK, """{"items":[]}""");

    [Theory]
    [InlineData("..%2F..%2Feditorial")]
    [InlineData("a%2Fb")]
    [InlineData("..%2F..%2F..%2Fv1%2Feditorial%2Fcontents")]
    public async Task An_encoded_slash_in_a_slug_stays_one_segment_under_catalog_contents(string encoded)
    {
        var stub = Ok();
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await client.GetAsync($"{BffRoutes.Contents}/{encoded}", Ct);
        await client.GetAsync($"{BffRoutes.Contents}/{encoded}/offline", Ct);

        stub.Requests.Should().HaveCount(2);
        foreach (var forwarded in stub.Requests)
        {
            var path = forwarded.Uri.AbsolutePath;
            path.Should().StartWith("/v1/catalog/contents/").And.NotContain("/editorial");
            var segment = path["/v1/catalog/contents/".Length..].Split('/')[0];
            // Routing ASP.NET nie dekoduje %2F w wartości trasy, więc slug to dosłownie "..%2F…"; klient Refit koduje go
            // ponownie (%252F) — serwis dostaje tę samą wartość sluga, co przy wywołaniu wprost, w jednym segmencie.
            path["/v1/catalog/contents/".Length..].Split('/').Length.Should().Be(forwarded.Uri.AbsolutePath.EndsWith("/offline", StringComparison.Ordinal) ? 2 : 1);
            Uri.UnescapeDataString(segment).Should().Be(encoded);
        }
    }

    [Fact]
    public async Task A_query_value_with_an_ampersand_cannot_add_a_parameter()
    {
        var stub = Ok();
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        await client.GetAsync($"{BffRoutes.Search}?q=sen%26experience%3Dfizjo%26language%3Den&tag=a%26experience%3Dfizjo", Ct);

        var query = HttpUtility.ParseQueryString(stub.Requests.Single().Uri.Query);
        query.GetValues("experience").Should().Equal("mental");
        query.GetValues("language").Should().Equal("pl");
        query["q"].Should().Be("sen&experience=fizjo&language=en");
        query["tag"].Should().Be("a&experience=fizjo");
    }

    [Fact]
    public async Task Concurrent_requests_of_two_users_each_carry_their_own_token_downstream()
    {
        var stub = new StubDownstream(async (_, ct) =>
        {
            await Task.Delay(Random.Shared.Next(0, 5), ct); // przeplatanie
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };
        });
        await using var host = fixture.MentalWith(() => stub);
        var tokens = new Dictionary<string, string>
        {
            ["anna"] = BffTokens.For(TestIdentity.Reader("anna", "mental", "pl")),
            ["jan"] = BffTokens.For(TestIdentity.Reader("jan", "mental", "pl")),
        };
        var clients = tokens.ToDictionary(t => t.Key, t => BffAppFixture.CreateClient(host, t.Value));
        try
        {
            var calls = Enumerable.Range(0, 100).Select(i =>
            {
                var user = i % 2 == 0 ? "anna" : "jan";
                return clients[user].GetAsync($"{BffRoutes.Suggest}?q={user}-{i}", Ct);
            });
            (await Task.WhenAll(calls)).Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

            stub.Requests.Should().HaveCount(100);
            foreach (var forwarded in stub.Requests)
            {
                var user = HttpUtility.ParseQueryString(forwarded.Uri.Query)["q"]!.Split('-')[0];
                forwarded.Authorization.Should().Be($"Bearer {tokens[user]}");
            }
        }
        finally
        {
            foreach (var client in clients.Values)
                client.Dispose();
        }
    }

    // Pin udokumentowanego odstępstwa (M4): przy poprawnym języku nieczytelny limit to 400 bad_request BFF-a,
    // także gdy serwis odpowiedziałby 403 (brak zakresu).
    [Fact]
    public async Task A_bad_limit_with_a_known_language_is_the_bffs_400_even_without_scope()
    {
        using var noScope = BffAppFixture.CreateClient(fixture.Mental, BffTokens.Create([new Claim("sub", "anna")], BffTokens.AllAudiences));

        await (await noScope.GetAsync($"{BffRoutes.Contents}?limit=abc", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
        await (await noScope.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }
}
