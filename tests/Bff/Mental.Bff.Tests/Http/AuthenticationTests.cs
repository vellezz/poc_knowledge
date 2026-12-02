using System.Net;
using Mental.Bff.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace Mental.Bff.Tests.Http;

/// <summary>
/// BFF sam waliduje token (własny odbiorca <c>mental-bff</c>) i bez ważnego tokenu nie woła serwisu; konfiguracja
/// tokenów i adresu serwisu jest sprawdzana przy starcie.
/// </summary>
public class AuthenticationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> InvalidTokens =>
    [
        TestTokens.For("user-1", "fizjo-bff", TestTokens.ServiceAudience),
        TestTokens.Create("user-1", DateTime.UtcNow.AddHours(-1), TestTokens.SigningKey, TestTokens.BffAudience),
        TestTokens.Create("user-1", DateTime.UtcNow.AddHours(1), "another-signing-key-with-at-least-32-bytes!", TestTokens.BffAudience),
    ];

    [Theory]
    [MemberData(nameof(InvalidTokens))]
    public Task A_token_for_another_audience_expired_or_signed_with_another_key_is_401(string token) => AssertUnauthorized(token);

    [Fact]
    public Task No_token_is_401() => AssertUnauthorized(null);

    private static async Task AssertUnauthorized(string? token)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new MentalBffHost(downstream);

        var response = await bff.ClientWithToken(token).GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"unauthorized\"");
        downstream.Calls.Should().Be(0, "bez ważnego tokenu BFF nie woła serwisu");
    }

    [Fact]
    public async Task Liveness_needs_no_token()
    {
        await using var bff = new MentalBffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));

        var response = await bff.ClientWithToken(null).GetAsync("/health/live", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("")]
    [InlineData("materials.test")]
    [InlineData("ftp://materials.test")]
    public void A_host_without_a_valid_service_address_does_not_start(string address)
    {
        using var bff = new MentalBffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"), ("Downstream:Materials:BaseAddress", address));

        var start = () => bff.CreateClient();

        start.Should().Throw<Exception>().Which.ToString().Should().Contain("BaseAddress");
    }

    [Fact]
    public void A_host_with_the_test_signing_key_outside_development_and_testing_does_not_start()
    {
        using var bff = new MentalBffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));
        using var production = bff.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        var start = () => production.CreateClient();

        start.Should().Throw<Exception>().Which.ToString().Should().Contain("SigningKey");
    }
}
