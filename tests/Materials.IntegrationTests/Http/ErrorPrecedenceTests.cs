using System.Net;
using System.Net.Http.Json;
using System.Text;
using Materials.Application;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Http;

[Collection("app")]
public class ErrorPrecedenceTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private HttpClient Reader(string? experience, string? language) => fixture.CreateClient(TestIdentity.ReaderWith(experience, language));

    private HttpClient WithoutSub(string? experience, string? language)
        => fixture.CreateClient(new TestIdentity([TestIdentity.ScopeClaim(TestIdentity.ReaderScopes)], language, experience));

    public static TheoryData<string> ReaderReads => [Routes.Catalog.Contents, $"{Routes.Catalog.Contents}/sen", Routes.Catalog.Sync, Routes.Me.Favorites, $"{Routes.Me.Courses}/{Guid.Empty}"];

    [Theory]
    [MemberData(nameof(ReaderReads))]
    public async Task A_missing_scope_wins_over_missing_parameters(string url)
    {
        using var client = fixture.CreateClient(TestIdentity.Scoped("u-1", MaterialsScopes.ContentRead));
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Catalog_needs_its_scope_and_me_needs_its_scope()
    {
        using var catalogOnly = fixture.CreateClient(TestIdentity.Scoped("u-1", MaterialsScopes.CatalogRead) with { Experience = "mental", Language = "pl" });
        using var activityOnly = fixture.CreateClient(TestIdentity.Scoped("u-1", MaterialsScopes.Activity) with { Experience = "mental", Language = "pl" });

        (await catalogOnly.GetAsync(Routes.Catalog.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        await (await catalogOnly.GetAsync(Routes.Me.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await catalogOnly.PostAsJsonAsync(Routes.Me.Events, new { events = Array.Empty<object>() }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await activityOnly.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        (await activityOnly.GetAsync(Routes.Me.Favorites, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_problem_the_framework_raises_carries_the_code_of_its_status()
    {
        using var anonymous = fixture.CreateAnonymousClient();
        using var reader = Reader("mental", "pl");

        await (await anonymous.GetAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await (await reader.GetAsync("/v1/nie-ma-takiej-trasy", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await reader.DeleteAsync(Routes.Catalog.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.MethodNotAllowed, "method_not_allowed");
        await (await reader.PostAsync(Routes.Me.Events, new StringContent("{}", Encoding.UTF8, "text/plain"), Ct))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "unsupported_media_type");
    }

    [Fact]
    public async Task A_missing_sub_wins_over_missing_parameters()
    {
        using var client = WithoutSub(null, null);
        await (await client.GetAsync(Routes.Me.Favorites, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task A_bad_query_value_wins_over_a_missing_sub()
    {
        using var client = WithoutSub(null, null);
        await (await client.GetAsync(Routes.Me.Favorites + "?limit=x", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_catalog_read_does_not_need_sub()
    {
        using var client = WithoutSub("mental", "pl");
        (await client.GetAsync(Routes.Catalog.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [MemberData(nameof(ReaderReads))]
    public async Task A_missing_experience_wins_over_a_missing_language(string url)
    {
        using var client = Reader(null, null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }

    [Theory]
    [MemberData(nameof(ReaderReads))]
    public async Task An_unknown_experience_wins_over_an_unknown_language(string url)
    {
        using var client = Reader("dieta", "de");
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=abc")]
    [InlineData(Routes.Me.Favorites + "?limit=x")]
    public async Task A_bad_query_value_wins_over_a_missing_experience(string url)
    {
        using var client = Reader(null, "pl");
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?experience=mental&experience=fizjo")]
    [InlineData(Routes.Me.Favorites + "?experience=mental&experience=fizjo")]
    public async Task A_repeated_experience_binds_its_first_value(string url)
    {
        using var client = Reader(null, "pl");
        (await client.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?limit=abc")]
    [InlineData(Routes.Me.Favorites + "?limit=x")]
    public async Task A_bad_query_value_wins_over_a_missing_language(string url)
    {
        using var client = Reader("mental", null);
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Theory]
    [InlineData(Routes.Catalog.Contents + "?type=wideo")]
    [InlineData(Routes.Catalog.Contents + "?cursor=xyz")]
    [InlineData(Routes.Me.Favorites + "?limit=0")]
    [InlineData(Routes.Me.History + "?status=porzucone")]
    [InlineData(Routes.Catalog.References + "?kind=nieznany")]
    [InlineData(Routes.Catalog.Search + "?q=")]
    public async Task An_unknown_language_wins_over_parameter_rules_of_the_application(string url)
    {
        using var client = Reader("mental", "de");
        await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_language");
    }

    [Fact]
    public async Task With_valid_experience_and_language_a_bad_query_value_is_400()
    {
        using var client = Reader("mental", "pl");
        await (await client.GetAsync(Routes.Catalog.Contents + "?limit=abc", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_malformed_body_wins_over_a_missing_sub()
    {
        using var client = WithoutSub("mental", null);
        var response = await client.PostAsync(Routes.Me.Events, new StringContent("{\"events\":[", Encoding.UTF8, "application/json"), Ct);
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task A_malformed_body_wins_over_a_missing_experience_and_language()
    {
        using var client = Reader(null, null);
        var batch = await client.PostAsync(Routes.Catalog.ContentsBatch, new StringContent("{\"slugs\":", Encoding.UTF8, "application/json"), Ct);
        await batch.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
        var events = await client.PostAsync(Routes.Me.Events, new StringContent("{\"events\":[", Encoding.UTF8, "application/json"), Ct);
        await events.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task Writing_events_needs_experience_but_not_language()
    {
        using var withoutLanguage = Reader("mental", null);
        using var withoutExperience = Reader(null, "pl");
        using var unknownExperience = Reader("dieta", "pl");
        var empty = new { events = Array.Empty<object>() };

        (await withoutLanguage.PostAsJsonAsync(Routes.Me.Events, empty, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        await (await withoutExperience.PostAsJsonAsync(Routes.Me.Events, empty, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
        await (await unknownExperience.PostAsJsonAsync(Routes.Me.Events, empty, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }

    [Fact]
    public async Task A_missing_experience_wins_over_an_invalid_batch()
    {
        using var client = Reader(null, null);
        await (await client.PostAsJsonAsync(Routes.Me.Events, new { events = (object?)null }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "invalid_experience");
    }
}
