using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Materials.Tests.Integration.Infrastructure;
using static Materials.Tests.Integration.Catalog.AdminApi;
using static Materials.Tests.Integration.Reader.ReaderApi;

namespace Materials.Tests.Integration.Reader;

/// <summary>Kontekst żądania czytelnika (język, experience), obsługa błędów bazy i liczba poleceń SQL na listę.</summary>
[Collection("app")]
public class ReaderRequestTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public static TheoryData<string> ReaderUrls => [Routes.Catalog.Contents, $"{Routes.Catalog.Contents}/sen", $"{Routes.Catalog.Contents}/sen/offline", Routes.Catalog.Courses, $"{Routes.Catalog.Courses}/kurs", Routes.Catalog.Sync, $"{Routes.Catalog.References}?kind=content&code=sen"];

    private HttpClient ReaderWithLanguage(string? acceptLanguage)
    {
        var client = fixture.CreateClient(new TestIdentity([new Claim("sub", "czytelnik-1"), new Claim("experience", "mental")]));
        if (acceptLanguage is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return client;
    }

    [Theory]
    [MemberData(nameof(ReaderUrls))]
    public async Task A_missing_accept_language_is_400(string url)
    {
        using var client = ReaderWithLanguage(null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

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
        using var client = ReaderWithLanguage(acceptLanguage);
        await (await client.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        await (await client.PostAsJsonAsync(Routes.Catalog.ContentsBatch, new { slugs = new[] { "sen" } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Fact]
    public async Task A_new_language_in_the_dictionary_is_accepted_without_deployment()
    {
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        (await editor.PutAsJsonAsync($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation = "German_PhoneBook_100_CI_AI" }, Ct))
            .IsSuccessStatusCode.Should().BeTrue();

        using var client = ReaderWithLanguage("de");
        (await client.ReadOkAsync($"{Routes.Catalog.Contents}?sort=title")).Items().Should().BeEmpty();
    }

    // --- obsługa błędów bazy ---

    [Fact]
    public async Task A_deadlock_victim_on_a_reader_or_admin_endpoint_is_503_retry_later()
    {
        var failing = new FailingCommands(() => SqlExceptionFactory.Create(SqlExceptionFactory.Deadlock));
        await using var factory = fixture.WithCatalogInterceptor(failing);
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory);
        using var admin = fixture.CreateClient(TestIdentity.Admin("operator"), factory);
        failing.Arm();

        foreach (var response in new[]
                 {
                     await reader.GetAsync(Routes.Catalog.Contents, Ct),
                     await admin.GetAsync(Routes.Editorial.Contents, Ct),
                     // SaveChanges opakowuje SqlException w DbUpdateException.
                     await admin.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "sen", type = "article" }, Ct),
                 })
        {
            var problem = await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "retry_later");
            response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(1));
            problem.ToString().Should().NotContain("deadlocked");
        }

        failing.Disarm();
        (await reader.GetAsync(Routes.Catalog.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_unhandled_exception_stays_500_internal_error_without_details()
    {
        var failing = new FailingCommands(() => new InvalidOperationException("tajny-szczegol-bazy"));
        await using var factory = fixture.WithCatalogInterceptor(failing);
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory);
        failing.Arm();

        var response = await reader.GetAsync(Routes.Catalog.Contents, Ct);
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "internal_error");
        problem.ToString().Should().NotContain("tajny-szczegol-bazy").And.NotContain("InvalidOperationException");
        response.Headers.RetryAfter.Should().BeNull();

        var otherSql = new FailingCommands(() => SqlExceptionFactory.Create(547, "constraint"));
        await using var factory2 = fixture.WithCatalogInterceptor(otherSql);
        using var reader2 = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory2);
        otherSql.Arm();
        await (await reader2.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "internal_error");
    }

    // --- liczba poleceń (bez N+1) ---

    [Fact]
    public async Task A_20_item_list_and_a_20_item_batch_use_a_constant_number_of_commands()
    {
        using var op = fixture.CreateClient(TestIdentity.Admin("operator"));
        await PutTagAsync(op, "sen", "pl", "Sen");
        await PutTagAsync(op, "stres", "pl", "Stres");
        var ids = new List<Guid>();
        for (var i = 0; i < 25; i++)
            ids.Add(await InsertPublishedAsync(fixture, $"m-{i:00}", $"M {i:00}", DateTimeOffset.UtcNow.AddMinutes(-i), tags: ["sen", "stres"]));

        foreach (var url in new[] { $"{Routes.Catalog.Contents}?limit=20", $"{Routes.Catalog.Contents}?limit=20&sort=title" })
        {
            var (list, commands) = await CommandCounter.CountAsync(fixture, client => client.ReadOkAsync(url));
            list.Items().Should().HaveCount(20);
            list.Items().Should().AllSatisfy(i => i.GetProperty("tags").GetArrayLength().Should().Be(2));
            commands.Should().BeLessThanOrEqualTo(3, url);
        }

        var (batch, batchCommands) = await CommandCounter.CountAsync(fixture, client => client.BatchOkAsync(new { ids = ids.Take(20) }));
        batch.GetArrayLength().Should().Be(20);
        batchCommands.Should().BeLessThanOrEqualTo(3);
    }
}
