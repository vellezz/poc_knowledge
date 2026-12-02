using System.Net;
using System.Net.Http.Json;
using Fizjo.Bff.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace Fizjo.Bff.Tests.Http;

/// <summary>
/// BFF fizjo podaje serwisowi zawsze <c>experience=fizjo</c> (parametr klienta jest ignorowany) i przyjmuje tylko tokeny
/// ze swoim odbiorcą <c>fizjo-bff</c>. Reszta zachowania (przekazanie, ETag, awarie) to ten sam kod co w Mental.Bff,
/// sprawdzany w <c>Mental.Bff.Tests</c>.
/// </summary>
public class ExperienceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Dictionary<string, string> Query(RecordedRequest request)
        => QueryHelpers.ParseQuery(request.Uri.Query).ToDictionary(p => p.Key, p => p.Value.ToString());

    [Theory]
    [InlineData("/v1/materials/contents?experience=mental", "/v1/catalog/contents")]
    [InlineData("/v1/materials/courses/kurs?experience=mental", "/v1/catalog/courses/kurs")]
    [InlineData("/v1/materials/me/favorites?experience=mental", "/v1/me/favorites")]
    public async Task Every_read_carries_the_fixed_fizjo_experience_whatever_the_client_sends(string bffPath, string servicePath)
    {
        var downstream = new StubDownstream(HttpStatusCode.NotFound, """{"status":404,"code":"not_found"}""", "application/problem+json");
        await using var bff = new FizjoBffHost(downstream);

        var response = await bff.Client(TestTokens.For(), "de").GetAsync(bffPath, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        downstream.Last.Uri.AbsolutePath.Should().Be(servicePath);
        Query(downstream.Last).Should().Contain("experience", "fizjo").And.Contain("language", "de");
    }

    [Fact]
    public async Task Events_carry_the_fixed_fizjo_experience()
    {
        var downstream = new StubDownstream(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new FizjoBffHost(downstream);

        await bff.Client(TestTokens.For()).PostAsJsonAsync("/v1/materials/me/events", new { events = Array.Empty<object>() }, Ct);

        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/me/events");
        Query(downstream.Last).Should().BeEquivalentTo(new Dictionary<string, string> { ["experience"] = "fizjo" });
    }

    [Fact]
    public async Task A_token_for_the_mental_bff_is_401()
    {
        var downstream = new StubDownstream(HttpStatusCode.OK, "{}");
        await using var bff = new FizjoBffHost(downstream);

        var response = await bff.Client(TestTokens.For("mental-bff", TestTokens.ServiceAudience)).GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        downstream.Requests.Should().BeEmpty();
    }
}
