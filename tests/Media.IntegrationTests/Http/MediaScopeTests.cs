using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Media.Application;
using Media.IntegrationTests.Infrastructure;

namespace Media.IntegrationTests.Http;

/// <summary>Every address of the registry asks for its own scope: a token with all the others is refused.</summary>
[Collection(MediaAppCollection.Name)]
public sealed class MediaScopeTests(MediaAppFixture app)
{
    private const string Code = "m_0123456789abcdefghijklmnop";

    private static readonly string[] All = [MediaScopes.Access, MediaScopes.Read, MediaScopes.Write, MediaScopes.Delete];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    // Reading the registry.
    [InlineData("POST", "/v1/media/search", MediaScopes.Read)]
    [InlineData("POST", "/v1/media/counts", MediaScopes.Read)]
    [InlineData("GET", "/v1/media/labels", MediaScopes.Read)]
    [InlineData("GET", $"/v1/media/{Code}", MediaScopes.Read)]
    [InlineData("POST", "/v1/media/lookup", MediaScopes.Read)]
    // Changing a file.
    [InlineData("POST", "/v1/media", MediaScopes.Write)]
    [InlineData("POST", "/v1/media/videos", MediaScopes.Write)]
    [InlineData("POST", "/v1/media/labels", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/name", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/rights", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/focal-point", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/file", MediaScopes.Write)]
    [InlineData("POST", $"/v1/media/{Code}/versions/0198a000-0000-7000-8000-000000000001/restore", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/texts/pl", MediaScopes.Write)]
    [InlineData("DELETE", $"/v1/media/{Code}/texts/pl", MediaScopes.Write)]
    [InlineData("PUT", $"/v1/media/{Code}/texts/pl/subtitles", MediaScopes.Write)]
    [InlineData("DELETE", $"/v1/media/{Code}/texts/pl/subtitles", MediaScopes.Write)]
    // Taking a file away and bringing it back.
    [InlineData("DELETE", $"/v1/media/{Code}", MediaScopes.Delete)]
    [InlineData("POST", $"/v1/media/bin/{Code}/restore", MediaScopes.Delete)]
    [InlineData("DELETE", $"/v1/media/bin/{Code}", MediaScopes.Delete)]
    // Addresses of the files for readers.
    [InlineData("POST", "/v1/media/resolve", MediaScopes.Access)]
    public async Task A_token_without_the_scope_of_an_address_is_refused_and_one_with_it_is_let_in(string method, string path, string scope)
    {
        using var without = app.Client([.. All.Where(other => other != scope)]);
        using var with = app.Client(All);
        using var anonymous = app.Client();

        (await SendAsync(anonymous, method, path)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(without, method, path)).Should().Be(HttpStatusCode.Forbidden);
        // Whatever the answer to a request that asks for nothing real, it is no longer a refusal of the token.
        (await SendAsync(with, method, path)).Should().NotBe(HttpStatusCode.Forbidden).And.NotBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT") request.Content = Body(path);
        using var response = await client.SendAsync(request, Ct);
        return response.StatusCode;
    }

    // The addresses that take a file are found by the kind of their body, so they get one of that kind.
    private static HttpContent Body(string path)
    {
        if (path != "/v1/media" && !path.EndsWith("/file", StringComparison.Ordinal) && !path.EndsWith("/subtitles", StringComparison.Ordinal))
            return JsonContent.Create(new { });
        var file = new ByteArrayContent("x"u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        return new MultipartFormDataContent { { file, "file", "x.png" } };
    }
}
