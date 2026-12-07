using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Bff.Tests;

public class DevTokenTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record TokenAnswer(string AccessToken, DateTimeOffset ExpiresAt);

    [Fact]
    public async Task With_the_test_key_the_bff_issues_a_token_for_itself_and_the_services_that_it_then_accepts()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NotFound, """{"status":404}""", "application/problem+json");
        await using var bff = new BffHost(downstream);
        using var anonymous = bff.ClientWithToken(null);

        var answer = await anonymous.GetFromJsonAsync<TokenAnswer>("/dev/token?sub=czytelnik-2", Ct);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(answer!.AccessToken);
        token.Subject.Should().Be("czytelnik-2");
        token.Audiences.Should().Contain([TestTokens.BffAudience, "materials-api", "media-api"]);
        token.Claims.Single(c => c.Type == "scope").Value.Should().NotBeEmpty();
        answer.ExpiresAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddHours(8), TimeSpan.FromMinutes(1));
        var validation = new TokenValidationParameters
        {
            ValidIssuer = TestTokens.Issuer,
            ValidAudiences = [TestTokens.BffAudience],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestTokens.SigningKey)),
        };
        (await new JsonWebTokenHandler().ValidateTokenAsync(answer.AccessToken, validation)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task The_scope_of_the_token_can_be_narrowed()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));
        using var anonymous = bff.ClientWithToken(null);

        var answer = await anonymous.GetFromJsonAsync<TokenAnswer>("/dev/token?scope=materials.catalog.read", Ct);

        new JwtSecurityTokenHandler().ReadJwtToken(answer!.AccessToken).Claims.Single(c => c.Type == "scope").Value
            .Should().Be("materials.catalog.read");
    }

    [Fact]
    public async Task The_token_endpoint_is_in_the_openapi_document_without_a_bearer_requirement()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));
        using var anonymous = bff.ClientWithToken(null);

        var document = await anonymous.GetFromJsonAsync<JsonElement>("/openapi/public.json", Ct);

        var operation = document.GetProperty("paths").GetProperty("/dev/token").GetProperty("get");
        operation.GetProperty("operationId").GetString().Should().Be("DevToken_Issue");
        operation.TryGetProperty("security", out _).Should().BeFalse();
        operation.GetProperty("responses").TryGetProperty("200", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Without_the_test_key_there_is_no_token_endpoint()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"), ("Auth:SigningKey", ""));
        using var anonymous = bff.ClientWithToken(null);
        anonymous.DefaultRequestHeaders.Authorization = null;

        var response = await anonymous.GetAsync("/dev/token", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
