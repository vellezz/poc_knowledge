using System.Net;
using System.Net.Http.Json;
using System.Text;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// Język z <c>Accept-Language</c> — przeniesione testy nagłówka z serwisu sprzed R4b (<c>ReaderRequestTests</c>,
/// <c>MyLibraryTests</c>, <c>SearchTests</c>, <c>BindingParityTests</c>, commit <c>b7ee04d</c>). BFF ustala język
/// według dawnych ścisłych reguł i podaje go serwisowi jako <c>language</c>; zły albo brakujący nagłówek kończy się
/// 400 <c>invalid_language</c>.
/// </summary>
[Collection("bff")]
public class AcceptLanguageTests(BffAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private HttpClient Reader(string? acceptLanguage)
        => fixture.MentalClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), acceptLanguage);

    public static TheoryData<string> ReaderUrls =>
    [
        BffRoutes.Contents, $"{BffRoutes.Contents}/sen", $"{BffRoutes.Contents}/sen/offline", BffRoutes.Courses,
        $"{BffRoutes.Courses}/kurs", BffRoutes.Sync, $"{BffRoutes.References}?kind=content&code=sen", $"{BffRoutes.Search}?q=sen",
        $"{BffRoutes.Suggest}?q=sen",
    ];

    public static TheoryData<string> MeUrls =>
    [
        BffRoutes.Favorites, BffRoutes.History, BffRoutes.Continue, $"{BffRoutes.MeContents}/{Guid.NewGuid()}/state",
        BffRoutes.MeCourses, $"{BffRoutes.MeCourses}/{Guid.NewGuid()}",
    ];

    // Port: ReaderRequestTests.A_missing_accept_language_is_400 (+ wyszukiwanie)
    [Theory]
    [MemberData(nameof(ReaderUrls))]
    public async Task A_missing_accept_language_is_400(string url)
    {
        using var client = Reader(null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    // Port: ReaderRequestTests.An_unknown_language_or_a_list_is_400
    [Theory]
    [InlineData("de")]
    [InlineData("pl, en")]
    [InlineData("pl;q=0.9")]
    [InlineData("pl-PL")]
    [InlineData("PL")]
    [InlineData("*")]
    [InlineData("")]
    public async Task An_unknown_language_or_a_list_is_400(string acceptLanguage)
    {
        using var client = Reader(acceptLanguage);
        await (await client.GetAsync(BffRoutes.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        await (await client.PostAsJsonAsync(BffRoutes.ContentsBatch, new { slugs = new[] { "sen" } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    // Port: ReaderRequestTests.A_new_language_in_the_dictionary_is_accepted_without_deployment
    [Fact]
    public async Task A_new_language_in_the_dictionary_is_accepted_without_deployment()
    {
        using var editor = fixture.Service.CreateClient(TestIdentity.Admin("editor"));
        (await editor.PutAsJsonAsync($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation = "German_PhoneBook_100_CI_AI" }, Ct))
            .IsSuccessStatusCode.Should().BeTrue();

        using var client = Reader("de");
        (await client.ReadOkAsync($"{BffRoutes.Contents}?sort=title")).Items().Should().BeEmpty();
    }

    // Port: MyLibraryTests.Reads_require_a_reader_token_with_sub_and_a_known_language (część z Accept-Language)
    [Theory]
    [MemberData(nameof(MeUrls))]
    public async Task Me_reads_without_or_with_an_unknown_accept_language_are_400(string url)
    {
        using var noLanguage = Reader(null);
        using var unknownLanguage = Reader("de");

        await (await noLanguage.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        await (await unknownLanguage.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    // Port: SearchTests.Language_must_be_one_dictionary_code
    [Theory]
    [InlineData(null)]
    [InlineData("de")]
    [InlineData("pl, en")]
    public async Task Search_language_must_be_one_dictionary_code(string? acceptLanguage)
    {
        using var client = Reader(acceptLanguage);
        await (await client.GetAsync($"{BffRoutes.Search}?q=sen", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    // Port: BindingParityTests.A_missing_language_wins_over_a_bad_query_value
    [Theory]
    [InlineData(BffRoutes.Contents + "?limit=abc")]
    [InlineData(BffRoutes.Favorites + "?limit=x")]
    public async Task A_missing_language_wins_over_a_bad_query_value(string url)
    {
        using var client = Reader(null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Theory]
    [InlineData(BffRoutes.Contents + "?limit=abc")]
    [InlineData(BffRoutes.Favorites + "?limit=x")]
    [InlineData(BffRoutes.Courses + "?limit=")]
    public async Task With_a_known_language_a_bad_query_value_is_400_bad_request(string url)
    {
        using var client = Reader("pl");
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    // Port: BindingParityTests.A_malformed_body_wins_over_a_missing_language
    [Fact]
    public async Task A_malformed_body_wins_over_a_missing_language()
    {
        using var client = Reader(null);
        var response = await client.PostAsync(BffRoutes.ContentsBatch, new StringContent("{\"slugs\":", Encoding.UTF8, "application/json"), Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_language_query_parameter_from_the_client_is_ignored()
    {
        using var noHeader = Reader(null);
        await (await noHeader.GetAsync($"{BffRoutes.Contents}?language=pl", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");

        using var op = fixture.Service.CreateClient(TestIdentity.Admin("operator"));
        await PublishAsync(op, "sen");
        using var polish = Reader("pl");
        (await polish.ReadOkAsync($"{BffRoutes.Contents}?language=en")).Items().Slugs().Should().Equal("sen");
    }

    [Fact]
    public async Task The_resolved_language_selects_the_content_version()
    {
        using var op = fixture.Service.CreateClient(TestIdentity.Admin("operator"));
        var (contentId, _) = await PublishAsync(op, "sen", Publishable("Sen"));
        await PublishVersionAsync(op, contentId, Publishable("Sleep"), language: "en");

        using var english = Reader("en");
        var detail = await english.ReadOkAsync($"{BffRoutes.Contents}/sen");
        detail.GetProperty("summary").GetProperty("title").GetString().Should().Be("Sleep");
        detail.GetProperty("summary").GetProperty("language").GetString().Should().Be("en");
    }
}
