using System.Net.Http.Headers;
using Materials.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Tests;

public sealed class BffHost(StubDownstream downstream, params (string Key, string Value)[] settings) : TestHost<Program>
{
    public const string ServiceAddress = "http://materials.test";

    public const string MediaAddress = "http://media.test";

    public HttpClient Client(string? acceptLanguage = "pl") => ClientWithToken(TestTokens.For(), acceptLanguage);

    public HttpClient ClientWithToken(string? token, string? acceptLanguage = "pl")
    {
        var client = CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (acceptLanguage is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Auth:Authority", TestTokens.Issuer);
        builder.UseSetting("Auth:Audiences:0", TestTokens.BffAudience);
        builder.UseSetting("Auth:SigningKey", TestTokens.SigningKey);
        builder.UseSetting("Downstream:Materials:BaseAddress", ServiceAddress);
        builder.UseSetting("Downstream:Materials:Resilience:Retry:Delay", "00:00:00.010");
        builder.UseSetting("Downstream:Media:BaseAddress", MediaAddress);
        builder.UseSetting("Downstream:Media:Resilience:Retry:Delay", "00:00:00.010");
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);
        // One stub answers every downstream service; a test tells them apart by the host of the request.
        builder.ConfigureTestServices(services =>
        {
            foreach (var client in new[] { "Materials", "Media", "MediaUpload", "MediaContent" })
                services.AddHttpClient(client).ConfigurePrimaryHttpMessageHandler(() => downstream);
        });
    }
}
