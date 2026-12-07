using System.Net;
using System.Net.Http.Json;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Reader;

[Collection("app")]
public class ReaderRequestTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public static TheoryData<string> ReaderUrls => [Routes.Catalog.Contents, $"{Routes.Catalog.Contents}/{Guid.Empty}", $"{Routes.Catalog.Contents}/{Guid.Empty}/offline", Routes.Catalog.Courses, $"{Routes.Catalog.Courses}/{Guid.Empty}", Routes.Catalog.Sync, $"{Routes.Catalog.References}?kind=content&code={Guid.Empty}", $"{Routes.Catalog.Search}?q=sen", $"{Routes.Catalog.Suggest}?q=sen", Routes.Me.Favorites, Routes.Me.History, Routes.Me.Continue, $"{Routes.Me.Contents}/{Guid.Empty}/state", Routes.Me.Courses, $"{Routes.Me.Courses}/{Guid.Empty}"];

    private HttpClient ReaderWith(string? experience, string? language) => fixture.CreateClient(TestIdentity.ReaderWith(experience, language));

    [Theory]
    [MemberData(nameof(ReaderUrls))]
    public async Task A_missing_language_parameter_is_400(string url)
    {
        using var client = ReaderWith("mental", null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Theory]
    [MemberData(nameof(ReaderUrls))]
    public async Task A_missing_experience_parameter_is_400(string url)
    {
        using var client = ReaderWith(null, "pl");
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }

    [Theory]
    [InlineData("de")]
    [InlineData("pl,en")]
    [InlineData("pl;q=0.9")]
    [InlineData("pl-PL")]
    [InlineData("PL")]
    [InlineData("*")]
    [InlineData("")]
    public async Task An_unknown_or_malformed_language_is_400(string language)
    {
        using var client = ReaderWith("mental", language);
        await (await client.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        await (await client.PostAsJsonAsync(Routes.Catalog.ContentsBatch, new { ids = new[] { Guid.Empty } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        await (await client.GetAsync(Routes.Me.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Theory]
    [InlineData("dieta")]
    [InlineData("mental,fizjo")]
    [InlineData("MENTAL")]
    [InlineData("mental ")]
    [InlineData("")]
    public async Task An_unknown_or_malformed_experience_is_400(string experience)
    {
        using var client = ReaderWith(experience, "pl");
        await (await client.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        await (await client.PostAsJsonAsync(Routes.Catalog.ContentsBatch, new { ids = new[] { Guid.Empty } }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        await (await client.GetAsync(Routes.Me.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        await (await client.PostAsJsonAsync(Routes.Me.Events, new { events = Array.Empty<object>() }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }

    [Fact]
    public async Task A_malformed_code_keeps_what_the_value_object_said_about_it()
    {
        using var badExperience = ReaderWith("MENTAL", "pl");
        using var badLanguage = ReaderWith("mental", "PL");
        using var unknown = ReaderWith("dieta", "pl");

        var experience = await (await badExperience.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        var language = await (await badLanguage.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
        var notInDictionary = await (await unknown.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");

        experience.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("experience");
        experience.GetProperty("errors")[0].GetProperty("code").GetString().Should().Be("invalid_value");
        language.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("language");
        notInDictionary.TryGetProperty("errors", out _).Should().BeFalse();
    }

    [Fact]
    public async Task A_new_language_in_the_dictionary_is_accepted_without_deployment()
    {
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        (await editor.PutAsJsonAsync($"{Routes.Editorial.Languages}/de", new { name = "Deutsch", collation = "German_PhoneBook_100_CI_AI" }, Ct))
            .IsSuccessStatusCode.Should().BeTrue();

        using var client = ReaderWith("mental", "de");
        (await client.ReadOkAsync($"{Routes.Catalog.Contents}?sort=title")).Items().Should().BeEmpty();
    }

    [Fact]
    public async Task A_new_experience_in_the_dictionary_is_accepted_without_deployment()
    {
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        (await editor.PutAsJsonAsync($"{Routes.Editorial.Experiences}/dieta", new { name = "Dieta" }, Ct)).IsSuccessStatusCode.Should().BeTrue();

        using var client = ReaderWith("dieta", "pl");
        (await client.ReadOkAsync(Routes.Catalog.Contents)).Items().Should().BeEmpty();
    }

    [Fact]
    public async Task The_service_ignores_accept_language()
    {
        using var client = ReaderWith("mental", null);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "pl");

        await (await client.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Fact]
    public async Task A_transient_fault_that_outlasts_the_retries_on_a_reader_or_admin_endpoint_is_503_retry_later()
    {
        var failing = new FailingCommands(() => SqlExceptionFactory.Create(SqlExceptionFactory.Deadlock));
        await using var factory = fixture.WithDbInterceptor(failing);
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory);
        using var admin = fixture.CreateClient(TestIdentity.Admin("operator"), factory);
        failing.Arm();

        foreach (var response in new[]
                 {
                     await reader.GetAsync(Routes.Catalog.Contents, Ct),
                     await admin.GetAsync(Routes.Editorial.Contents, Ct),
                     await admin.PostAsJsonAsync(Routes.Editorial.Contents, new { type = "article" }, Ct),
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
    public async Task Another_unhandled_exception_stays_500_without_details()
    {
        var failing = new FailingCommands(() => new InvalidOperationException("tajny-szczegol-bazy"));
        await using var factory = fixture.WithDbInterceptor(failing);
        using var reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory);
        failing.Arm();

        var response = await reader.GetAsync(Routes.Catalog.Contents, Ct);
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError);
        problem.ToString().Should().NotContain("tajny-szczegol-bazy").And.NotContain("InvalidOperationException");
        response.Headers.RetryAfter.Should().BeNull();

        var otherSql = new FailingCommands(() => SqlExceptionFactory.Create(547, "constraint"));
        await using var factory2 = fixture.WithDbInterceptor(otherSql);
        using var reader2 = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"), factory2);
        otherSql.Arm();
        await (await reader2.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.InternalServerError);
    }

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
