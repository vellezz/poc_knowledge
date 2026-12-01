using System.Net;
using System.Text;
using System.Web;
using Bff.Tests.Infrastructure;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Bff.Tests.Integration;

/// <summary>
/// BFF nie przekształca treści (decyzja R6a: każdy endpoint jest przekazaniem strumieniowym, bez typowanej deserializacji):
/// ciało odpowiedzi serwisu — także nieznane pola, <c>null</c> i swobodny JSON <c>ContentDetail.body</c> — dociera do
/// klienta bajt w bajt, a ciało żądania klienta do serwisu tak samo.
/// </summary>
[Collection("bff")]
public class PassThroughTests(BffAppFixture fixture) : IAsyncLifetime
{
    private static readonly TestIdentity Reader = TestIdentity.Reader("czytelnik-1", "mental", "pl");

    public async ValueTask InitializeAsync() => await fixture.Service.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private const string Unknown = """{"items":[{"id":"7a0f","slug":"sen","nowePole":{"zagniezdzone":[1,null,"x"]},"pustePole":null,"liczba":1.50}],"nextCursor":null,"zupelnieNowe":true}""";

    public static TheoryData<string> GetUrls =>
    [
        BffRoutes.Contents, $"{BffRoutes.Contents}/sen", $"{BffRoutes.Contents}/sen/offline", BffRoutes.Courses, $"{BffRoutes.Courses}/kurs",
        BffRoutes.Sync, BffRoutes.References, BffRoutes.Search, BffRoutes.Suggest, BffRoutes.Favorites, BffRoutes.History,
        BffRoutes.Continue, $"{BffRoutes.MeContents}/{Guid.NewGuid()}/state", BffRoutes.MeCourses, $"{BffRoutes.MeCourses}/{Guid.NewGuid()}",
    ];

    [Theory]
    [MemberData(nameof(GetUrls))]
    public async Task Unknown_members_and_nulls_of_a_response_survive_byte_for_byte(string url)
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, Unknown);
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));

        var response = await client.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(Unknown);
    }

    [Fact]
    public async Task The_content_detail_with_its_free_form_body_is_the_service_response_byte_for_byte()
    {
        using var op = fixture.Service.CreateClient(TestIdentity.Admin("operator"));
        await PutTermAsync(op, "melatonina", "pl", "Melatonina", "Hormon snu.");
        await PublishAsync(op, "sen", Publishable("Sen", "## Sen {#s1}\n\nZa sen odpowiada [melatonina](term:melatonina).\n\n:::checklist{#l1 title=\"Przed snem\"}\n- [ ] Wyłącz ekran {#i1}\n:::"));
        using var service = fixture.Service.CreateClient(Reader);
        using var bff = fixture.MentalClient(Reader);

        var direct = await (await service.GetAsync($"{Routes.Catalog.Contents}/sen", Ct)).Content.ReadAsByteArrayAsync(Ct);
        var viaBff = await (await bff.GetAsync($"{BffRoutes.Contents}/sen", Ct)).Content.ReadAsByteArrayAsync(Ct);

        viaBff.Should().Equal(direct);
        System.Text.Json.JsonDocument.Parse(viaBff).RootElement.GetProperty("body").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Object);
    }

    [Fact]
    public async Task A_request_body_with_unknown_members_and_nulls_reaches_the_service_byte_for_byte()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader));
        const string body = """{"events":[{"clientEventId":"0193c4a0-0000-7000-8000-000000000001","type":"progress","occurredAt":"2026-11-01T10:00:00Z","contentId":null,"nieznane":{"a":[null]}}],"dodatkowe":null}""";

        var response = await client.PostAsync($"{BffRoutes.Events}?experience=fizjo&language=en",
            new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var forwarded = stub.Requests.Single();
        forwarded.Method.Should().Be(HttpMethod.Post);
        forwarded.Uri.AbsolutePath.Should().Be("/v1/me/events");
        Encoding.UTF8.GetString(forwarded.Body!).Should().Be(body);
        forwarded.ContentType.Should().Be("application/json; charset=utf-8");
        var query = HttpUtility.ParseQueryString(forwarded.Uri.Query);
        query.AllKeys.Should().Equal("experience");
        query["experience"].Should().Be("mental");
    }

    [Fact]
    public async Task Query_values_are_forwarded_as_the_client_sent_them_with_the_fixed_experience_and_the_resolved_language()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, """{"items":[]}""");
        await using var host = fixture.MentalWith(() => stub);
        using var client = BffAppFixture.CreateClient(host, BffTokens.For(Reader), acceptLanguage: "en");

        await client.GetAsync($"{BffRoutes.Contents}?type=audio&tag=sen&tag=stres&level=basic&ageBand=adult&sort=title&cursor=abc&limit=5&experience=fizjo&nieznany=1", Ct);

        var forwarded = stub.Requests.Single();
        forwarded.Uri.AbsolutePath.Should().Be("/v1/catalog/contents");
        var query = HttpUtility.ParseQueryString(forwarded.Uri.Query);
        query.AllKeys.Should().BeEquivalentTo("experience", "language", "type", "tag", "level", "ageBand", "sort", "cursor", "limit");
        query["experience"].Should().Be("mental");
        query["language"].Should().Be("en");
        query["tag"].Should().Be("sen,stres", "powtórzony parametr: wartości połączone przecinkiem, jak w serwisie");
        query["limit"].Should().Be("5");
        query["cursor"].Should().Be("abc");
    }
}
