using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.IdentityModel.Tokens;
using static Materials.Tests.Integration.Catalog.AdminApi;

namespace Materials.Tests.Integration.Catalog;

/// <summary>Macierz dawnych ról panelu (D5) przełożonych na zestawy zakresów oraz utwardzenie uwierzytelnienia.</summary>
[Collection("app")]
public class AdminAuthTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<(Guid ContentId, Guid VersionId, string RowVersion)> ArrangeDraftAsync()
    {
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));
        return await CreateDraftAsync(editor);
    }

    [Theory]
    [InlineData("author", HttpStatusCode.Created, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData("editor", HttpStatusCode.Created, HttpStatusCode.OK, HttpStatusCode.Created)]
    [InlineData("operator", HttpStatusCode.Created, HttpStatusCode.OK, HttpStatusCode.Created)]
    [InlineData("reviewer", HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task Panel_roles_follow_D5(string role, HttpStatusCode createContent, HttpStatusCode saveDraft, HttpStatusCode putTag)
    {
        var (contentId, versionId, rowVersion) = await ArrangeDraftAsync();
        using var client = fixture.CreateClient(TestIdentity.Admin(role));

        (await client.PostAsJsonAsync(Routes.Editorial.Contents, new { slug = "nowy", type = "article" }, Ct)).StatusCode.Should().Be(createContent);
        (await SaveAsync(client, versionId, rowVersion, Command("Akapit."))).StatusCode.Should().Be(saveDraft);
        (await client.PutAsJsonAsync($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" }, Ct)).StatusCode.Should().Be(putTag);

        // Odczyt panelu jest dla każdej roli, także recenzenta.
        (await client.GetAsync(Routes.Editorial.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"{Routes.Editorial.Contents}/{contentId}", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"{Routes.Editorial.Versions}/{versionId}", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(Routes.Editorial.Languages, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reviewer_cannot_create_versions()
    {
        var (contentId, versionId, _) = await ArrangeDraftAsync();
        await SetStateAsync(fixture, versionId, Materials.Catalog.Domain.Common.VersionState.Published);
        using var reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer"));

        await (await reviewer.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "pl" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData(Routes.Editorial.Contents)]
    [InlineData(Routes.Editorial.Tags)]
    [InlineData(Routes.Editorial.Experiences)]
    public async Task A_reader_token_gets_403_on_admin_endpoints(string url)
    {
        using var reader = fixture.CreateClient(TestIdentity.Reader("user-1", "mental", "pl"));

        await (await reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task A_token_without_the_required_scope_gets_403_on_admin_endpoints()
    {
        using var client = fixture.CreateClient(TestIdentity.Scoped("internal-1", "materials.internal"));

        await (await client.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData("author")]
    [InlineData("editor")]
    [InlineData("operator")]
    [InlineData("reviewer")]
    public async Task A_role_scope_token_without_sub_is_403(string role)
    {
        var (contentId, versionId, rowVersion) = await ArrangeDraftAsync();
        using var client = fixture.CreateClient(new TestIdentity([TestIdentity.ScopeClaim(TestIdentity.RoleScopes(role))]));

        await (await client.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await client.PostAsJsonAsync($"{Routes.Editorial.Contents}/{contentId}/versions", new { language = "en" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await SaveAsync(client, versionId, rowVersion, Command("Akapit."))).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
        await (await client.PutAsJsonAsync($"{Routes.Editorial.Tags}/sen/pl", new { name = "Sen" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Anonymous_requests_get_401_problem()
    {
        using var client = fixture.CreateAnonymousClient();

        await (await client.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task An_unknown_route_is_closed_by_the_fallback_policy_and_404_problem_when_authenticated()
    {
        using var anonymous = fixture.CreateAnonymousClient();
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"));

        await (await anonymous.GetAsync($"{Routes.Editorial.Root}/nie-ma-takiego", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
        await (await editor.GetAsync($"{Routes.Editorial.Root}/nie-ma-takiego", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
        await (await editor.GetAsync($"{Routes.Editorial.Versions}/nie-guid", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "not_found");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_symmetric_test_key_is_refused_outside_development_and_testing(string environment)
    {
        await using var host = fixture.WithEnvironment(environment);

        var start = () => host.CreateClient();

        start.Should().Throw<Exception>().Where(e => e.ToString().Contains("Auth:SigningKey"));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task The_symmetric_test_key_is_accepted_in_the_testing_environment()
    {
        await using var host = fixture.WithEnvironment("Testing");
        using var editor = fixture.CreateClient(TestIdentity.Admin("editor"), host);

        (await editor.GetAsync(Routes.Editorial.Contents, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Tokens_signed_with_another_algorithm_are_rejected()
    {
        // Ten sam klucz i poprawne claimy, ale HS512 — dozwolony jest wyłącznie HS256.
        var token = new JwtSecurityToken(TestIdentity.Issuer, TestIdentity.Audience,
            [new Claim("sub", "panel-1"), TestIdentity.ScopeClaim(TestIdentity.RoleScopes("operator"))],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestIdentity.SigningKey)), SecurityAlgorithms.HmacSha512));
        using var client = fixture.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));

        await (await client.GetAsync(Routes.Editorial.Contents, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }
}
