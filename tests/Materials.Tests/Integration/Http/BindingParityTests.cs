using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Http;

/// <summary>
/// Wiązanie żądania tak jak w pierwotnym API (minimal API): parametry zapytania jako tekst z połączonymi przecinkiem
/// powtórzeniami, pusta wartość liczby lub identyfikatora to 400, błędy tożsamości i języka wygrywają z błędem parametru
/// zapytania, a błąd ciała jest pierwszy; ciało JSON tylko z typem JSON, głębokość do 64.
/// </summary>
[Collection("app")]
public class BindingParityTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private HttpClient Editor() => fixture.CreateClient(TestIdentity.Admin("operator"));

    private HttpClient Reader() => fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"));

    private HttpClient Token(string? language, params Claim[] claims) => fixture.CreateClient(new TestIdentity(claims, language));

    // --- wartości parametrów zapytania ---

    [Theory]
    [InlineData(Routes.Editorial.Contents + "?limit=")]
    [InlineData(Routes.Editorial.Contents + "?limit=1&limit=2")]
    [InlineData(Routes.Editorial.Versions + "/compare?left=&right=")]
    [InlineData(Routes.Editorial.ReviewDue + "?limit=")]
    public async Task An_empty_or_repeated_number_or_id_query_value_is_400_bad_request(string url)
    {
        using var client = Editor();
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=")]
    [InlineData(Routes.Catalog.Contents + "?limit=1&limit=2")]
    [InlineData(Routes.Me.Favorites + "?limit=")]
    public async Task An_empty_or_repeated_reader_number_is_400_bad_request(string url)
    {
        using var client = Reader();
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Theory]
    [InlineData(Routes.Editorial.Contents + "?state=draft&state=published")]
    [InlineData(Routes.Editorial.Courses + "?state=draft&state=published")]
    public async Task Repeated_text_values_are_joined_with_a_comma(string url)
    {
        using var client = Editor();
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?sort=title&sort=newest")]
    [InlineData(Routes.Me.History + "?status=started&status=completed")]
    public async Task Repeated_reader_text_values_are_joined_with_a_comma(string url)
    {
        using var client = Reader();
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_parameter");
    }

    // --- pierwszeństwo błędów ---

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=abc")]
    [InlineData(Routes.Me.Favorites + "?limit=x")]
    public async Task A_missing_language_wins_over_a_bad_query_value(string url)
    {
        using var client = Token(null, new Claim("sub", "czytelnik-1"), new Claim("experience", "mental"));
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Fact]
    public async Task A_missing_sub_wins_over_a_bad_query_value()
    {
        using var client = Token("pl", new Claim("experience", "mental"));
        await (await client.GetAsync(Routes.Me.Favorites + "?limit=x", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=abc")]
    [InlineData(Routes.Me.Favorites + "?limit=x")]
    public async Task Two_experiences_win_over_a_bad_query_value(string url)
    {
        using var client = Token("pl", new Claim("sub", "czytelnik-1"), new Claim("experience", "mental"), new Claim("experience", "fizjo"));
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=abc")]
    [InlineData(Routes.Me.Favorites + "?limit=x")]
    public async Task A_missing_experience_wins_over_a_bad_query_value(string url)
    {
        using var client = Token("pl", new Claim("sub", "czytelnik-1"));
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task A_malformed_body_wins_over_a_missing_sub()
    {
        using var client = Token("pl", new Claim("experience", "mental"));
        var response = await client.PostAsync(Routes.Me.Events, new StringContent("{\"events\":[", Encoding.UTF8, "application/json"), Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_malformed_body_wins_over_a_missing_language()
    {
        using var client = Token(null, new Claim("sub", "czytelnik-1"), new Claim("experience", "mental"));
        var response = await client.PostAsync(Routes.Catalog.ContentsBatch, new StringContent("{\"slugs\":", Encoding.UTF8, "application/json"), Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    // --- ciało JSON ---

    private static StringContent Nested(int depth, string mediaType = "application/json")
        => new($"{{\"slug\":\"gleboki\",\"type\":\"article\",\"extra\":{new string('[', depth)}{new string(']', depth)}}}", Encoding.UTF8, mediaType);

    [Fact]
    public async Task A_body_nested_deeper_than_32_but_within_64_is_read()
    {
        using var client = Editor();
        (await client.PostAsync(Routes.Editorial.Contents, Nested(50), Ct)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task A_body_nested_deeper_than_64_is_400_bad_request()
    {
        using var client = Editor();
        await (await client.PostAsync(Routes.Editorial.Contents, Nested(70), Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_text_json_body_is_415()
    {
        using var client = Editor();
        var content = new StringContent("{\"slug\":\"tekst\",\"type\":\"article\"}", Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/json");
        await (await client.PostAsync(Routes.Editorial.Contents, content, Ct)).ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task An_empty_text_plain_event_batch_is_415()
    {
        using var client = Reader();
        await (await client.PostAsync(Routes.Me.Events, new StringContent("", Encoding.UTF8, "text/plain"), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task A_required_body_that_is_missing_without_content_type_is_400_bad_request()
    {
        using var client = Editor();
        await (await client.PostAsync(Routes.Editorial.Contents, null, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task An_empty_required_text_plain_body_is_415()
    {
        using var client = Editor();
        await (await client.PostAsync(Routes.Editorial.Contents, new StringContent("", Encoding.UTF8, "text/plain"), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task An_empty_required_json_body_is_400_bad_request()
    {
        using var client = Editor();
        await (await client.PostAsync(Routes.Editorial.Contents, new StringContent("", Encoding.UTF8, "application/json"), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task An_empty_json_event_batch_is_400_invalid_batch()
    {
        using var client = Reader();
        await (await client.PostAsync(Routes.Me.Events, new StringContent("", Encoding.UTF8, "application/json"), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_batch");
    }

    [Fact]
    public async Task A_missing_event_batch_without_content_type_is_400_invalid_batch()
    {
        using var client = Reader();
        await (await client.PostAsync(Routes.Me.Events, null, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_batch");
    }
}
