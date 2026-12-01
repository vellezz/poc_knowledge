using System.Net;
using System.Net.Http.Json;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// Experience to stała BFF-a — klient nie może jej wybrać. Zastępuje testy serwisu sprzed R4b oparte na claimie
/// <c>experience</c> (<c>SearchTests.Experience_cannot_be_taken_from_the_query_string</c>,
/// <c>BindingParityTests.Two_experiences_…</c>, <c>A_missing_experience_…</c>, commit <c>b7ee04d</c>). Decyzja: parametry
/// <c>experience</c>/<c>experiences</c> klienta są <b>ignorowane</b> (BFF przekazuje tylko parametry, które zna).
/// </summary>
[Collection("bff")]
public class ExperienceTests(BffAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.Service.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _mental = fixture.MentalClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"));
    private readonly HttpClient _fizjo = fixture.FizjoClient(TestIdentity.Reader("czytelnik-1", "fizjo", "pl"));

    public async ValueTask InitializeAsync()
    {
        await fixture.Service.ResetAsync();
        await PublishAsync(_operator, "tylko-mental", Publishable("Melatonina mental", "Melatonina i sen.", "mental"));
        await PublishAsync(_operator, "tylko-fizjo", Publishable("Melatonina fizjo", "Melatonina i ruch.", "fizjo"));
        await PublishAsync(_operator, "wspolny", Publishable("Melatonina wspólna", "Melatonina dla obu.", "mental", "fizjo"));
        while (await fixture.Service.DispatchOnceAsync() > 0)
        {
            // indeks wyszukiwania dostaje wszystkie zdarzenia
        }
    }

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _mental.Dispose();
        _fizjo.Dispose();
        return ValueTask.CompletedTask;
    }

    public static TheoryData<string> ClientExperienceAttempts =>
    [
        "", "?experience=fizjo", "?experiences=fizjo", "?experience=fizjo&experiences=fizjo", "?experience=mental&experience=fizjo",
        "?experience=", "?experience=nieznane",
    ];

    [Theory]
    [MemberData(nameof(ClientExperienceAttempts))]
    public async Task The_mental_bff_lists_only_mental_contents_whatever_the_client_sends(string query)
    {
        (await _mental.ReadOkAsync(BffRoutes.Contents + query)).Items().Slugs().Should().BeEquivalentTo("tylko-mental", "wspolny");
        (await _fizjo.ReadOkAsync(BffRoutes.Contents + query.Replace("fizjo", "mental", StringComparison.Ordinal)))
            .Items().Slugs().Should().BeEquivalentTo("tylko-fizjo", "wspolny");
    }

    [Fact]
    public async Task A_detail_of_the_other_experience_is_404_even_when_the_client_asks_for_it()
    {
        await (await _mental.GetAsync($"{BffRoutes.Contents}/tylko-fizjo?experience=fizjo", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await _fizjo.GetAsync($"{BffRoutes.Contents}/tylko-mental?experience=mental", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        (await _mental.GetAsync($"{BffRoutes.Contents}/tylko-mental", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _fizjo.GetAsync($"{BffRoutes.Contents}/tylko-fizjo", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // Port: SearchTests.Experience_cannot_be_taken_from_the_query_string
    [Fact]
    public async Task Search_and_batch_cannot_be_widened_to_the_other_experience()
    {
        var found = await _mental.ReadOkAsync($"{BffRoutes.Search}?q=melatonina&experience=fizjo&experiences=fizjo");
        found.Items().Select(i => i.GetProperty("content").GetProperty("slug").GetString()).Should().BeEquivalentTo("tylko-mental", "wspolny");

        var response = await _mental.PostAsJsonAsync($"{BffRoutes.ContentsBatch}?experience=fizjo",
            new { slugs = new[] { "tylko-fizjo", "tylko-mental" } }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var batch = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct);
        batch.EnumerateArray().Slugs().Should().Equal("tylko-mental");
    }
}
