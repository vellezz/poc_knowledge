extern alias fizjo;
extern alias mental;
using System.Net;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Catalog;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Bff.Tests.Integration;

/// <summary>
/// Start hostów z konfiguracją jak we wdrożeniu: tylko <c>Auth:*</c> i <c>Downstream:Materials:BaseAddress</c>, bez
/// opcjonalnej sekcji odporności (fix round 1, C1); zły adres serwisu i klucz testowy poza Development/Testing
/// zatrzymują host przy starcie (I1, M7).
/// </summary>
[Collection("bff")]
public class HostStartupTests(BffAppFixture fixture)
{
    private static (string, string)[] Minimal(string audience, string baseAddress = BffAppFixture.ServiceAddress) =>
    [
        ("Auth:Authority", TestIdentity.Issuer),
        ("Auth:Audiences:0", audience),
        ("Auth:SigningKey", TestIdentity.SigningKey),
        ("Downstream:Materials:BaseAddress", baseAddress),
    ];

    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    private static async Task ShouldServeAsync<T>(WebApplicationFactory<T> host, string audience)
        where T : class
    {
        var configuration = (IConfiguration)host.Services.GetService(typeof(IConfiguration))!;
        configuration.GetSection("Downstream:Materials:Resilience").Exists().Should().BeFalse("ta konfiguracja nie ma sekcji odporności");

        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader, audience, TestIdentity.Audience));
        var response = await client.GetAsync(BffRoutes.Contents, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_mental_host_starts_and_serves_without_a_resilience_section()
    {
        await using var host = fixture.Bare<mental::Program>("Testing", Minimal(BffTokens.MentalAudience));
        await ShouldServeAsync(host, BffTokens.MentalAudience);
    }

    [Fact]
    public async Task The_fizjo_host_starts_and_serves_without_a_resilience_section()
    {
        await using var host = fixture.Bare<fizjo::Program>("Testing", Minimal(BffTokens.FizjoAudience));
        await ShouldServeAsync(host, BffTokens.FizjoAudience);
    }

    [Theory]
    [InlineData("")]
    [InlineData("materials.local/api")]
    [InlineData("ftp://materials.local")]
    public async Task A_host_without_a_valid_service_address_does_not_start(string baseAddress)
    {
        await using var host = fixture.Bare<mental::Program>("Testing", Minimal(BffTokens.MentalAudience, baseAddress));

        var start = () => host.CreateClient();

        start.Should().Throw<Microsoft.Extensions.Options.OptionsValidationException>().WithMessage("*BaseAddress*");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task A_host_with_the_test_signing_key_outside_development_and_testing_does_not_start(string environment)
    {
        await using var host = fixture.Bare<mental::Program>(environment, Minimal(BffTokens.MentalAudience));

        var start = () => host.CreateClient();

        start.Should().Throw<InvalidOperationException>().WithMessage("*Auth:SigningKey*");
    }

    [Fact]
    public async Task An_expired_token_is_401()
    {
        var expired = BffTokens.Create(Reader.Claims, DateTime.UtcNow.AddMinutes(-10), BffTokens.AllAudiences);
        using var client = BffAppFixture.CreateClient(fixture.Mental, expired);

        await (await client.GetAsync(BffRoutes.Contents, TestContext.Current.CancellationToken))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }
}
